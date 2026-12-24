using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.PhotonFusion
{
    public sealed class FusionBackend : INetworkBackend, IRoomListBackend, IServerRttProvider
    {
        public const string BackendId = "fusion";

        public const BackendCapabilities SupportedCapabilities =
            BackendCapabilities.SharedMode |
            BackendCapabilities.HostMigration |
            BackendCapabilities.RoomList;

        private const int OneNetKey = 0x4F4E4554;
        private const byte FlagHostOnly = 1;

        // Fusion RPCs on the normal channels are limited to 512 bytes; bigger messages use data streaming.
        private const int MaxRpcPacketBytes = 448;

        private static readonly ModuleLog Log = new ModuleLog("Fusion");
        private static readonly Dictionary<NetworkRunner, FusionBackend> ByRunner = new Dictionary<NetworkRunner, FusionBackend>();

        private readonly Dictionary<int, PlayerRef> _players = new Dictionary<int, PlayerRef>();
        private readonly Queue<byte[]> _loopback = new Queue<byte[]>();

        private NetworkRunner _runner;
        private NetworkRunner _lobbyRunner;
        private FusionCallbacks _callbacks;
        private bool _starting;
        private bool _stopping;
        private int _streamSequence;

        public string Id => BackendId;
        public BackendCapabilities Capabilities => SupportedCapabilities;
        public object Native => _runner;

        public bool IsConnected => _runner != null && _runner.IsRunning && !_starting;
        public bool IsHost => IsConnected && (_runner.IsSharedModeMasterClient || _runner.IsServer);
        public int LocalPlayerId => _runner != null && _runner.IsRunning ? _runner.LocalPlayer.PlayerId : PlayerIds.None;
        public string SessionName => IsConnected ? _runner.SessionInfo.Name : null;
        public bool IsBrowsing => _lobbyRunner != null;

        public int ServerRttMs
        {
            get
            {
                if (!IsConnected) return -1;
                try
                {
                    double rtt = _runner.GetPlayerRtt(PlayerRef.None);
                    if (rtt <= 0) rtt = _runner.GetPlayerRtt(_runner.LocalPlayer);
                    return rtt > 0 ? (int)Math.Round(rtt * 1000.0) : -1;
                }
                catch
                {
                    return -1;
                }
            }
        }

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;
        public event Action<IReadOnlyList<RoomInfo>> RoomListUpdated;

        // Lets add-ons such as voice attach components to the runner before the session starts.
        public static event Action<NetworkRunner> GameRunnerCreated;

        private FusionCallbacks Callbacks => _callbacks ??= new FusionCallbacks(this);

        internal static FusionBackend ForRunner(NetworkRunner runner) =>
            runner != null && ByRunner.TryGetValue(runner, out var backend) ? backend : null;

        public async Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
            if (_runner != null) return OneNetErrors.Session.AlreadyActive;
            if (args.Topology != NetworkTopology.Shared)
                return OneNetErrors.Core.NotSupported.With("The Fusion adapter supports Shared mode only for now.");

            // One Photon connection at a time: leave the lobby before entering a session.
            await StopBrowsingAsync();

            bool joinOnly = args.JoinMode == SessionJoinMode.Join || args.JoinMode == SessionJoinMode.Random;
            var startArgs = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                // An empty name makes Fusion join a random session that matches SessionProperties.
                SessionName = string.IsNullOrEmpty(args.SessionName) ? null : args.SessionName,
                PlayerCount = args.MaxPlayers,
                IsOpen = args.IsOpen,
                IsVisible = args.IsVisible,
                EnableClientSessionCreation = !joinOnly,
                SessionProperties = ToSessionProperties(args.Properties),
                CustomPhotonAppSettings = CreateAppSettings(args.Region)
            };

            var runner = CreateRunner("[OneNet] Fusion Runner");
            _runner = runner;
            ByRunner[runner] = this;
            try
            {
                GameRunnerCreated?.Invoke(runner);
            }
            catch (Exception e)
            {
                Log.Error($"GameRunnerCreated handler threw: {e}");
            }
            _starting = true;

            StartGameResult result;
            try
            {
                result = await runner.StartGame(startArgs);
            }
            catch (Exception e)
            {
                _starting = false;
                DestroyRunner();
                return OneNetErrors.Session.ConnectionFailed.With(e.Message);
            }

            _starting = false;

            // StopAsync or Dispose ran while Fusion was starting.
            if (runner != _runner) return OneNetErrors.Session.Cancelled;

            if (!result.Ok)
            {
                DestroyRunner();
                return MapStartFailure(result, args.SessionName ?? "quick match");
            }

            if (cancellationToken.IsCancellationRequested)
            {
                await ShutdownRunnerAsync();
                return OneNetErrors.Session.Cancelled;
            }

            Log.Info($"Started Fusion session '{runner.SessionInfo.Name}' in region '{runner.SessionInfo.Region}'");
            return Result.Ok();
        }

        public async Task StopAsync()
        {
            if (_runner == null) return;

            await ShutdownRunnerAsync();
            Disconnected?.Invoke(DisconnectReason.Requested, null);
        }

        public async Task<Result> StartBrowsingAsync(string region, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
            if (_lobbyRunner != null) return Result.Ok();
            if (_runner != null) return OneNetErrors.Session.AlreadyActive;

            var lobby = CreateRunner("[OneNet] Fusion Lobby");
            _lobbyRunner = lobby;

            StartGameResult result;
            try
            {
                result = await lobby.JoinSessionLobby(SessionLobby.Shared, customAppSettings: CreateAppSettings(region));
            }
            catch (Exception e)
            {
                await StopBrowsingAsync();
                return OneNetErrors.Session.ConnectionFailed.With(e.Message);
            }

            // StopBrowsingAsync ran while the lobby was joining.
            if (lobby != _lobbyRunner) return OneNetErrors.Session.Cancelled;

            if (!result.Ok)
            {
                // A failed JoinSessionLobby already shuts the runner down and destroys it.
                _lobbyRunner = null;
                return MapStartFailure(result, "lobby");
            }

            if (cancellationToken.IsCancellationRequested)
            {
                await StopBrowsingAsync();
                return OneNetErrors.Session.Cancelled;
            }

            Log.Info($"Browsing rooms in region '{lobby.LobbyInfo.Region}'");
            return Result.Ok();
        }

        public async Task StopBrowsingAsync()
        {
            var lobby = _lobbyRunner;
            if (lobby == null) return;
            _lobbyRunner = null;

            try
            {
                await lobby.Shutdown();
            }
            catch (Exception e)
            {
                Log.Warning($"Leaving the lobby failed: {e.Message}");
            }
            finally
            {
                if (lobby != null)
                {
                    lobby.RemoveCallbacks(Callbacks);
                    if (lobby.gameObject != null) Object.Destroy(lobby.gameObject);
                }
            }
        }

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            if (!IsConnected) return;

            switch (target)
            {
                case MessageTarget.All:
                    Loopback(payload);
                    Broadcast(payload, 0, delivery);
                    break;

                case MessageTarget.Others:
                    Broadcast(payload, 0, delivery);
                    break;

                case MessageTarget.Host:
                    if (IsHost) Loopback(payload);
                    else SendToHost(payload, delivery);
                    break;

                case MessageTarget.Player:
                    if (playerId == LocalPlayerId) Loopback(payload);
                    else if (_players.TryGetValue(playerId, out var player)) SendTo(player, payload, delivery);
                    break;
            }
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
            if (_runner != null) _ = ShutdownRunnerAsync();
            if (_lobbyRunner != null) _ = StopBrowsingAsync();
        }

        internal void HandlePlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner) return;
            _players[player.PlayerId] = player;
            PlayerJoined?.Invoke(player.PlayerId);
        }

        internal void HandlePlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner) return;
            _players.Remove(player.PlayerId);
            PlayerLeft?.Invoke(player.PlayerId);
        }

        internal void HandleShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (runner == _lobbyRunner)
            {
                _lobbyRunner = null;
                return;
            }

            if (runner != _runner || _starting || _stopping) return;

            Log.Warning($"Fusion runner shut down: {reason}");
            DestroyRunner();
            Disconnected?.Invoke(MapShutdown(reason), reason.ToString());
        }

        internal void HandleSessionList(NetworkRunner runner, List<SessionInfo> sessions)
        {
            if (runner != _lobbyRunner) return;

            var rooms = new List<RoomInfo>(sessions.Count);
            foreach (var session in sessions)
            {
                if (session == null) continue;
                rooms.Add(new RoomInfo(session.Name, session.PlayerCount, session.MaxPlayers, session.IsOpen,
                    ToTextProperties(session.Properties)));
            }

            RoomListUpdated?.Invoke(rooms);
        }

        internal void HandleRpc(int senderId, byte[] packet, DeliveryMode delivery) =>
            Deliver(senderId, packet, delivery);

        internal void HandleData(NetworkRunner runner, PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (runner != _runner) return;

            // Fusion does not report the original sender of streamed data in Shared mode, so it travels in the key.
            key.GetInts(out int keyId, out _, out int senderId, out _);
            if (keyId != OneNetKey) return;

            Deliver(senderId > 0 ? senderId : sender.PlayerId, data.ToArray(), DeliveryMode.Reliable);
        }

        private void Deliver(int senderId, byte[] packet, DeliveryMode delivery)
        {
            if (packet.Length < 1) return;

            byte flags = packet[0];
            if ((flags & FlagHostOnly) != 0 && !IsHost) return;

            MessageReceived?.Invoke(senderId, new ArraySegment<byte>(packet, 1, packet.Length - 1), delivery);
        }

        private void Broadcast(ArraySegment<byte> payload, byte flags, DeliveryMode delivery)
        {
            if (_players.Count <= 1) return;

            var packet = Pack(payload, flags);
            if (packet.Length <= MaxRpcPacketBytes)
            {
                if (delivery == DeliveryMode.Reliable) OneNetFusionRpc.Rpc_Reliable(_runner, packet);
                else OneNetFusionRpc.Rpc_Unreliable(_runner, packet);
                return;
            }

            int localId = LocalPlayerId;
            foreach (var pair in _players)
                if (pair.Key != localId) Stream(pair.Value, packet);
        }

        private void SendToHost(ArraySegment<byte> payload, DeliveryMode delivery)
        {
            // The Shared mode master client acts as host. If it can't be resolved, receivers filter a broadcast instead.
            PlayerRef master;
            try
            {
                master = _runner.GetMasterClient();
            }
            catch
            {
                master = PlayerRef.None;
            }

            if (master != PlayerRef.None && _players.ContainsKey(master.PlayerId)) SendTo(master, payload, delivery);
            else Broadcast(payload, FlagHostOnly, delivery);
        }

        private void SendTo(PlayerRef player, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            var packet = Pack(payload, 0);
            if (packet.Length <= MaxRpcPacketBytes)
            {
                if (delivery == DeliveryMode.Reliable) OneNetFusionRpc.Rpc_ReliableTo(_runner, player, packet);
                else OneNetFusionRpc.Rpc_UnreliableTo(_runner, player, packet);
                return;
            }

            Stream(player, packet);
        }

        private void Stream(PlayerRef player, byte[] packet)
        {
            // Fusion treats data with the same key as one transfer, so every message gets its own key.
            var key = ReliableKey.FromInts(OneNetKey, unchecked(++_streamSequence), LocalPlayerId);
            _runner.SendReliableDataToPlayer(player, key, packet);
        }

        private static byte[] Pack(ArraySegment<byte> payload, byte flags)
        {
            var packet = new byte[payload.Count + 1];
            packet[0] = flags;
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, packet, 1, payload.Count);
            return packet;
        }

        private NetworkRunner CreateRunner(string objectName)
        {
            var go = new GameObject(objectName);
            Object.DontDestroyOnLoad(go);

            var runner = go.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            runner.AddCallbacks(Callbacks);
            return runner;
        }

        private async Task ShutdownRunnerAsync()
        {
            var runner = _runner;
            if (runner == null) return;

            _stopping = true;
            try
            {
                if (runner.IsRunning) await runner.Shutdown();
            }
            catch (Exception e)
            {
                Log.Warning($"Fusion shutdown failed: {e.Message}");
            }
            finally
            {
                DestroyRunner();
                _stopping = false;
            }
        }

        private void DestroyRunner()
        {
            var runner = _runner;
            _runner = null;
            _players.Clear();
            _loopback.Clear();

            if (runner == null) return;
            ByRunner.Remove(runner);
            runner.RemoveCallbacks(Callbacks);
            if (runner.gameObject != null) Object.Destroy(runner.gameObject);
        }

        private void Loopback(ArraySegment<byte> payload)
        {
            var copy = new byte[payload.Count];
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, copy, 0, payload.Count);
            _loopback.Enqueue(copy);
        }

        private static FusionAppSettings CreateAppSettings(string region)
        {
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            if (!IsAutoRegion(region)) settings.FixedRegion = region;
            return settings;
        }

        private static Dictionary<string, SessionProperty> ToSessionProperties(Dictionary<string, string> properties)
        {
            if (properties == null || properties.Count == 0) return null;

            var result = new Dictionary<string, SessionProperty>();
            foreach (var pair in properties) result[pair.Key] = pair.Value;
            return result;
        }

        private static Dictionary<string, string> ToTextProperties(IReadOnlyDictionary<string, SessionProperty> properties)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (properties == null) return result;

            foreach (var pair in properties)
            {
                var value = pair.Value;
                if (value.IsString) result[pair.Key] = (string)value;
                else if (value.IsInt) result[pair.Key] = ((int)value).ToString(CultureInfo.InvariantCulture);
                else if (value.PropertyValue is bool flag) result[pair.Key] = flag ? "true" : "false";
                else result[pair.Key] = value.PropertyValue?.ToString();
            }

            return result;
        }

        private static bool IsAutoRegion(string region) =>
            string.IsNullOrWhiteSpace(region) ||
            string.Equals(region, SessionOptions.AutoRegion, StringComparison.OrdinalIgnoreCase);

        private static OneNetError MapStartFailure(StartGameResult result, string sessionName)
        {
            switch (result.ShutdownReason)
            {
                case ShutdownReason.GameIsFull:
                    return OneNetErrors.Session.RoomFull.With(sessionName);
                case ShutdownReason.GameNotFound:
                    return OneNetErrors.Session.RoomNotFound.With(sessionName);
                case ShutdownReason.GameIdAlreadyExists:
                    return OneNetErrors.Session.RoomExists.With(sessionName);
                case ShutdownReason.InvalidAuthentication:
                case ShutdownReason.CustomAuthenticationFailed:
                    return OneNetErrors.Session.AuthFailed.With(result.ShutdownReason.ToString());
                case ShutdownReason.PhotonCloudTimeout:
                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout:
                    return OneNetErrors.Session.Timeout.With(result.ShutdownReason.ToString());
                case ShutdownReason.InvalidRegion:
                    return OneNetErrors.Session.ConnectionFailed.With("Invalid region. Check Session > Region in OneNet settings.");
                default:
                    return OneNetErrors.Session.ConnectionFailed.With($"{result.ShutdownReason}: {result.ErrorMessage}");
            }
        }

        private static DisconnectReason MapShutdown(ShutdownReason reason)
        {
            switch (reason)
            {
                case ShutdownReason.Ok:
                    return DisconnectReason.Requested;
                case ShutdownReason.PhotonCloudTimeout:
                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout:
                    return DisconnectReason.Timeout;
                case ShutdownReason.DisconnectedByPluginLogic:
                    return DisconnectReason.Kicked;
                default:
                    return DisconnectReason.ConnectionLost;
            }
        }
    }
}
