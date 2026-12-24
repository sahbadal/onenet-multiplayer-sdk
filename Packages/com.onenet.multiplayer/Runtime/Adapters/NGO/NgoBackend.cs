using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Netcode
{
    public sealed class NgoBackend : INetworkBackend
    {
        public const string BackendId = "ngo";

        public const BackendCapabilities SupportedCapabilities =
            BackendCapabilities.SharedMode |
            BackendCapabilities.HostClient;

        private const string MessageName = "OneNet";
        private const float ProbeSeconds = 2.5f;
        private const float JoinSeconds = 8f;
        private const int MaxUnreliableBytes = 1100;

        private const byte KindData = 1;
        private const byte KindRelay = 2;
        private const byte KindRoster = 3;

        private static readonly ModuleLog Log = new ModuleLog("NGO");

        private readonly SortedSet<int> _players = new SortedSet<int>();
        private readonly Queue<byte[]> _loopback = new Queue<byte[]>();

        private NetworkManager _manager;
        private UnityTransport _transport;
        private bool _ownsManager;
        private bool _isServer;
        private bool _connected;
        private bool _stopping;
        private int _maxPlayers = 8;
        private string _sessionName;
        private TaskCompletionSource<bool> _clientConnect;

        public string Id => BackendId;
        public BackendCapabilities Capabilities => SupportedCapabilities;
        public object Native => _manager;

        public bool IsConnected => _connected && _manager != null && _manager.IsListening;
        public bool IsHost => IsConnected && _isServer;
        public int LocalPlayerId => IsConnected ? ToPlayer(_manager.LocalClientId) : PlayerIds.None;
        public string SessionName => IsConnected ? _sessionName : null;

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        public async Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
            if (_manager != null && _manager.IsListening) return OneNetErrors.Session.AlreadyActive;

            NgoAddress.Resolve(args.SessionName, out string host, out ushort port);
            _sessionName = string.IsNullOrWhiteSpace(args.SessionName) ? $"{host}:{port}" : args.SessionName.Trim();
            _maxPlayers = Mathf.Max(1, args.MaxPlayers);

            EnsureManager();
            await WaitForShutdownAsync();

            switch (args.JoinMode)
            {
                case SessionJoinMode.Create:
                    return StartHost(host, port);

                case SessionJoinMode.Join:
                case SessionJoinMode.Random:
                {
                    var joined = await StartClientAsync(host, port, JoinSeconds, cancellationToken);
                    return joined.IsSuccess || joined.Error != OneNetErrors.Session.Timeout
                        ? joined
                        : OneNetErrors.Session.RoomNotFound.With($"No host answered at {host}:{port}.");
                }

                default:
                {
                    // No matchmaker: try to join, and host if nobody answers.
                    var joined = await StartClientAsync(host, port, ProbeSeconds, cancellationToken);
                    if (joined.IsSuccess || joined.Error != OneNetErrors.Session.Timeout) return joined;

                    await WaitForShutdownAsync();
                    if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
                    return StartHost(host, port);
                }
            }
        }

        public async Task StopAsync()
        {
            if (_manager == null || !_manager.IsListening) return;

            bool wasConnected = _connected;
            _stopping = true;
            try
            {
                _manager.Shutdown();
                await WaitForShutdownAsync();
            }
            finally
            {
                ResetSession();
                _stopping = false;
            }

            if (wasConnected) Disconnected?.Invoke(DisconnectReason.Requested, null);
        }

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            if (!IsConnected) return;

            int localId = LocalPlayerId;
            if (target == MessageTarget.All) Loopback(payload);
            if (target == MessageTarget.Player && playerId == localId)
            {
                Loopback(payload);
                return;
            }
            if (target == MessageTarget.Host && _isServer)
            {
                Loopback(payload);
                return;
            }

            if (_isServer)
            {
                Route(localId, target, playerId, payload, delivery);
                return;
            }

            var packet = new byte[payload.Count + 7];
            packet[0] = KindData;
            packet[1] = (byte)target;
            WriteInt(packet, 2, playerId);
            packet[6] = (byte)delivery;
            Buffer.BlockCopy(payload.Array, payload.Offset, packet, 7, payload.Count);
            SendPacket(NetworkManager.ServerClientId, packet, delivery);
        }

        public void Poll(float deltaTime)
        {
            int count = _loopback.Count;
            int localId = LocalPlayerId;

            for (int i = 0; i < count && _loopback.Count > 0; i++)
            {
                var data = _loopback.Dequeue();
                try
                {
                    MessageReceived?.Invoke(localId, new ArraySegment<byte>(data), DeliveryMode.Reliable);
                }
                catch (Exception e)
                {
                    Log.Error($"Message handler threw: {e}");
                }
            }
        }

        public void Dispose()
        {
            if (_manager == null) return;

            _stopping = true;
            Unsubscribe();
            if (_manager.IsListening) _manager.Shutdown();
            if (_ownsManager && _manager != null) Object.Destroy(_manager.gameObject);

            _manager = null;
            _transport = null;
            ResetSession();
        }

        private Result StartHost(string host, ushort port)
        {
            _transport.SetConnectionData(host, port, "0.0.0.0");
            if (!_manager.StartHost())
                return OneNetErrors.Session.ConnectionFailed.With($"Could not host on port {port}. Is it already in use?");

            RegisterHandler();
            _isServer = true;
            _connected = true;

            int localId = ToPlayer(_manager.LocalClientId);
            _players.Add(localId);
            PlayerJoined?.Invoke(localId);

            Log.Info($"Hosting on port {port}");
            return Result.Ok();
        }

        private async Task<Result> StartClientAsync(string host, ushort port, float timeoutSeconds,
            CancellationToken cancellationToken)
        {
            _transport.SetConnectionData(host, port);
            _clientConnect = new TaskCompletionSource<bool>();

            if (!_manager.StartClient())
                return OneNetErrors.Session.ConnectionFailed.With("NGO could not start the client.");

            RegisterHandler();

            var timeout = Task.Delay(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
            var finished = await Task.WhenAny(_clientConnect.Task, timeout);
            bool connected = finished == _clientConnect.Task && _clientConnect.Task.Result;
            _clientConnect = null;

            if (connected)
            {
                _connected = true;
                Log.Info($"Joined host at {host}:{port}");
                return Result.Ok();
            }

            string reason = _manager.DisconnectReason;
            _stopping = true;
            _manager.Shutdown();
            await WaitForShutdownAsync();
            _stopping = false;
            ResetSession();

            if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
            if (!string.IsNullOrEmpty(reason) && reason.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0)
                return OneNetErrors.Session.RoomFull.With(reason);
            if (finished != _clientConnect?.Task && !string.IsNullOrEmpty(reason))
                return OneNetErrors.Session.ConnectionFailed.With(reason);
            return OneNetErrors.Session.Timeout.With($"{host}:{port}");
        }

        private void EnsureManager()
        {
            if (_manager != null) return;

            var existing = NetworkManager.Singleton;
            if (existing != null)
            {
                _manager = existing;
                _ownsManager = false;
                _transport = existing.GetComponent<UnityTransport>();
                if (_transport == null) _transport = existing.gameObject.AddComponent<UnityTransport>();
            }
            else
            {
                var go = new GameObject("[OneNet] NGO");
                Object.DontDestroyOnLoad(go);
                _transport = go.AddComponent<UnityTransport>();
                _manager = go.AddComponent<NetworkManager>();
                _ownsManager = true;
            }

            if (_manager.NetworkConfig == null) _manager.NetworkConfig = new NetworkConfig();
            var config = _manager.NetworkConfig;
            config.NetworkTransport = _transport;
            config.PlayerPrefab = null;
            // OneNet leaves scene loading to the game.
            config.EnableSceneManagement = false;
            config.ConnectionApproval = true;
            _manager.ConnectionApprovalCallback = Approve;

            _manager.OnClientConnectedCallback += OnClientConnected;
            _manager.OnClientDisconnectCallback += OnClientDisconnected;
            _manager.OnTransportFailure += OnTransportFailure;
        }

        private void Unsubscribe()
        {
            if (_manager == null) return;

            _manager.OnClientConnectedCallback -= OnClientConnected;
            _manager.OnClientDisconnectCallback -= OnClientDisconnected;
            _manager.OnTransportFailure -= OnTransportFailure;
            if (_manager.ConnectionApprovalCallback == Approve) _manager.ConnectionApprovalCallback = null;
        }

        private void RegisterHandler()
        {
            var messaging = _manager.CustomMessagingManager;
            messaging?.UnregisterNamedMessageHandler(MessageName);
            messaging?.RegisterNamedMessageHandler(MessageName, OnNamedMessage);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Approved = _players.Count < _maxPlayers;
            if (!response.Approved) response.Reason = "Room is full.";
        }

        private void OnClientConnected(ulong clientId)
        {
            if (_isServer)
            {
                int playerId = ToPlayer(clientId);
                if (clientId != _manager.LocalClientId && _players.Add(playerId))
                {
                    PlayerJoined?.Invoke(playerId);
                    BroadcastRoster();
                }
                return;
            }

            if (clientId == _manager.LocalClientId) _clientConnect?.TrySetResult(true);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (_stopping) return;

            if (_isServer)
            {
                if (clientId == _manager.LocalClientId) return;

                int playerId = ToPlayer(clientId);
                if (_players.Remove(playerId))
                {
                    PlayerLeft?.Invoke(playerId);
                    BroadcastRoster();
                }
                return;
            }

            if (_clientConnect != null)
            {
                _clientConnect.TrySetResult(false);
                return;
            }

            if (!_connected) return;

            string reason = _manager.DisconnectReason;
            ResetSession();
            Disconnected?.Invoke(DisconnectReason.HostLeft, string.IsNullOrEmpty(reason) ? "The host closed the session." : reason);
        }

        private void OnTransportFailure()
        {
            if (_stopping) return;

            _clientConnect?.TrySetResult(false);
            if (!_connected) return;

            ResetSession();
            Disconnected?.Invoke(DisconnectReason.ConnectionLost, "Transport failure.");
        }

        private void OnNamedMessage(ulong senderClientId, FastBufferReader reader)
        {
            int length = reader.Length - reader.Position;
            if (length < 1) return;

            var data = new byte[length];
            reader.ReadBytesSafe(ref data, length);

            try
            {
                if (_isServer)
                {
                    if (data[0] != KindData || data.Length < 7) return;

                    // The host stamps the sender itself, so clients can't pretend to be someone else.
                    int senderId = ToPlayer(senderClientId);
                    var target = (MessageTarget)data[1];
                    int targetPlayer = ReadInt(data, 2);
                    var delivery = (DeliveryMode)data[6];
                    Route(senderId, target, targetPlayer, new ArraySegment<byte>(data, 7, data.Length - 7), delivery);
                    return;
                }

                if (senderClientId != NetworkManager.ServerClientId) return;

                if (data[0] == KindRelay && data.Length >= 6)
                {
                    int senderId = ReadInt(data, 1);
                    var delivery = (DeliveryMode)data[5];
                    MessageReceived?.Invoke(senderId, new ArraySegment<byte>(data, 6, data.Length - 6), delivery);
                }
                else if (data[0] == KindRoster)
                {
                    ApplyRoster(data);
                }
            }
            catch (Exception e)
            {
                Log.Error($"Message handler threw: {e}");
            }
        }

        private void Route(int senderId, MessageTarget target, int targetPlayer, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            int localId = LocalPlayerId;
            byte[] relay = null;

            foreach (int recipient in _players)
            {
                if (recipient == senderId) continue;

                bool wanted;
                switch (target)
                {
                    case MessageTarget.All:
                    case MessageTarget.Others:
                        wanted = true;
                        break;
                    case MessageTarget.Host:
                        wanted = recipient == localId;
                        break;
                    case MessageTarget.Player:
                        wanted = recipient == targetPlayer;
                        break;
                    default:
                        wanted = false;
                        break;
                }

                if (!wanted) continue;

                if (recipient == localId)
                {
                    MessageReceived?.Invoke(senderId, payload, delivery);
                    continue;
                }

                if (relay == null)
                {
                    relay = new byte[payload.Count + 6];
                    relay[0] = KindRelay;
                    WriteInt(relay, 1, senderId);
                    relay[5] = (byte)delivery;
                    Buffer.BlockCopy(payload.Array, payload.Offset, relay, 6, payload.Count);
                }

                SendPacket(ToClient(recipient), relay, delivery);
            }
        }

        private void BroadcastRoster()
        {
            var packet = new byte[1 + 4 + _players.Count * 4];
            packet[0] = KindRoster;
            WriteInt(packet, 1, _players.Count);

            int offset = 5;
            foreach (int playerId in _players)
            {
                WriteInt(packet, offset, playerId);
                offset += 4;
            }

            int localId = LocalPlayerId;
            foreach (int playerId in _players)
                if (playerId != localId) SendPacket(ToClient(playerId), packet, DeliveryMode.Reliable);
        }

        private void ApplyRoster(byte[] data)
        {
            int count = ReadInt(data, 1);
            if (count < 0 || data.Length < 5 + count * 4) return;

            var roster = new SortedSet<int>();
            for (int i = 0; i < count; i++) roster.Add(ReadInt(data, 5 + i * 4));

            foreach (int playerId in new List<int>(_players))
            {
                if (roster.Contains(playerId)) continue;
                _players.Remove(playerId);
                PlayerLeft?.Invoke(playerId);
            }

            foreach (int playerId in roster)
                if (_players.Add(playerId)) PlayerJoined?.Invoke(playerId);
        }

        private void SendPacket(ulong clientId, byte[] packet, DeliveryMode delivery)
        {
            var messaging = _manager?.CustomMessagingManager;
            if (messaging == null) return;

            var networkDelivery = delivery == DeliveryMode.Unreliable && packet.Length <= MaxUnreliableBytes
                ? NetworkDelivery.Unreliable
                : NetworkDelivery.ReliableFragmentedSequenced;

            using (var writer = new FastBufferWriter(packet.Length, Allocator.Temp))
            {
                writer.WriteBytesSafe(packet);
                messaging.SendNamedMessage(MessageName, clientId, writer, networkDelivery);
            }
        }

        private async Task WaitForShutdownAsync()
        {
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_manager != null && _manager.ShutdownInProgress && Time.realtimeSinceStartup < deadline)
                await Task.Yield();
        }

        private void ResetSession()
        {
            _connected = false;
            _isServer = false;
            _players.Clear();
            _loopback.Clear();
            _clientConnect = null;
        }

        private void Loopback(ArraySegment<byte> payload)
        {
            var copy = new byte[payload.Count];
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, copy, 0, payload.Count);
            _loopback.Enqueue(copy);
        }

        // NGO client ids start at 0 for the host; OneNet player ids start at 1.
        private static int ToPlayer(ulong clientId) => (int)clientId + 1;
        private static ulong ToClient(int playerId) => (ulong)(playerId - 1);

        private static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        private static int ReadInt(byte[] buffer, int offset) =>
            buffer[offset] | buffer[offset + 1] << 8 | buffer[offset + 2] << 16 | buffer[offset + 3] << 24;
    }
}
