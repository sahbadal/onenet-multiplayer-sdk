using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.PhotonFusion
{
    public sealed class FusionBackend : INetworkBackend
    {
        public const string BackendId = "fusion";

        public const BackendCapabilities SupportedCapabilities =
            BackendCapabilities.SharedMode |
            BackendCapabilities.HostMigration;

        private const int OneNetKey = 0x4F4E4554;
        private const byte FlagHostOnly = 1;

        private static readonly ModuleLog Log = new ModuleLog("Fusion");
        private static readonly ReliableKey MessageKey = ReliableKey.FromInts(OneNetKey);

        private readonly Dictionary<int, PlayerRef> _players = new Dictionary<int, PlayerRef>();
        private readonly Queue<byte[]> _loopback = new Queue<byte[]>();

        private NetworkRunner _runner;
        private FusionCallbacks _callbacks;
        private bool _starting;
        private bool _stopping;
        private bool _warnedUnreliable;

        public string Id => BackendId;
        public BackendCapabilities Capabilities => SupportedCapabilities;
        public object Native => _runner;

        public bool IsConnected => _runner != null && _runner.IsRunning && !_starting;
        public bool IsHost => IsConnected && (_runner.IsSharedModeMasterClient || _runner.IsServer);
        public int LocalPlayerId => _runner != null && _runner.IsRunning ? _runner.LocalPlayer.PlayerId : PlayerIds.None;

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        public async Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (cancellationToken.IsCancellationRequested) return OneNetErrors.Session.Cancelled;
            if (_runner != null) return OneNetErrors.Session.AlreadyActive;
            if (args.Topology != NetworkTopology.Shared)
                return OneNetErrors.Core.NotSupported.With("The Fusion adapter supports Shared mode only for now.");

            var appSettings = PhotonAppSettings.Global.AppSettings.GetCopy();
            if (!IsAutoRegion(args.Region)) appSettings.FixedRegion = args.Region;

            var startArgs = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = args.SessionName,
                PlayerCount = args.MaxPlayers,
                IsOpen = args.IsOpen,
                IsVisible = args.IsVisible,
                EnableClientSessionCreation = args.JoinMode != SessionJoinMode.Join,
                SessionProperties = ToSessionProperties(args.Properties),
                CustomPhotonAppSettings = appSettings
            };

            var runner = CreateRunner();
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
                return MapStartFailure(result, args.SessionName);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                await ShutdownRunnerAsync();
                return OneNetErrors.Session.Cancelled;
            }

            Log.Info($"Started Fusion session '{args.SessionName}' in region '{runner.SessionInfo.Region}'");
            return Result.Ok();
        }

        public async Task StopAsync()
        {
            if (_runner == null) return;

            await ShutdownRunnerAsync();
            Disconnected?.Invoke(DisconnectReason.Requested, null);
        }

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            if (!IsConnected) return;

            if (delivery == DeliveryMode.Unreliable && !_warnedUnreliable)
            {
                _warnedUnreliable = true;
                Log.Info("Unreliable messages are sent reliably on Fusion for now.");
            }

            switch (target)
            {
                case MessageTarget.All:
                    Loopback(payload);
                    SendToOthers(payload, 0);
                    break;

                case MessageTarget.Others:
                    SendToOthers(payload, 0);
                    break;

                case MessageTarget.Host:
                    // Shared mode has no fixed host address, so receivers drop it unless they are the master client.
                    if (IsHost) Loopback(payload);
                    else SendToOthers(payload, FlagHostOnly);
                    break;

                case MessageTarget.Player:
                    if (playerId == LocalPlayerId) Loopback(payload);
                    else if (_players.TryGetValue(playerId, out var player)) SendPacket(player, payload, 0);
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
        }

        internal void HandlePlayerJoined(PlayerRef player)
        {
            _players[player.PlayerId] = player;
            PlayerJoined?.Invoke(player.PlayerId);
        }

        internal void HandlePlayerLeft(PlayerRef player)
        {
            _players.Remove(player.PlayerId);
            PlayerLeft?.Invoke(player.PlayerId);
        }

        internal void HandleShutdown(ShutdownReason reason)
        {
            if (_starting || _stopping || _runner == null) return;

            Log.Warning($"Fusion runner shut down: {reason}");
            DestroyRunner();
            Disconnected?.Invoke(MapShutdown(reason), reason.ToString());
        }

        internal void HandleData(PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            key.GetInts(out int keyId, out _, out _, out _);
            if (keyId != OneNetKey || data.Length < 1) return;

            byte flags = data[0];
            if ((flags & FlagHostOnly) != 0 && !IsHost) return;

            // Fusion's span is only valid during the callback, so the payload is copied.
            var payload = data.Slice(1).ToArray();
            MessageReceived?.Invoke(sender.PlayerId, new ArraySegment<byte>(payload), DeliveryMode.Reliable);
        }

        private NetworkRunner CreateRunner()
        {
            var go = new GameObject("[OneNet] Fusion Runner");
            Object.DontDestroyOnLoad(go);

            _runner = go.AddComponent<NetworkRunner>();
            _runner.ProvideInput = false;

            _callbacks ??= new FusionCallbacks(this);
            _runner.AddCallbacks(_callbacks);
            return _runner;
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
            runner.RemoveCallbacks(_callbacks);
            if (runner.gameObject != null) Object.Destroy(runner.gameObject);
        }

        private void SendToOthers(ArraySegment<byte> payload, byte flags)
        {
            int localId = LocalPlayerId;
            foreach (var pair in _players)
                if (pair.Key != localId) SendPacket(pair.Value, payload, flags);
        }

        private void SendPacket(PlayerRef player, ArraySegment<byte> payload, byte flags)
        {
            var packet = new byte[payload.Count + 1];
            packet[0] = flags;
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, packet, 1, payload.Count);
            _runner.SendReliableDataToPlayer(player, MessageKey, packet);
        }

        private void Loopback(ArraySegment<byte> payload)
        {
            var copy = new byte[payload.Count];
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, copy, 0, payload.Count);
            _loopback.Enqueue(copy);
        }

        private static Dictionary<string, SessionProperty> ToSessionProperties(Dictionary<string, string> properties)
        {
            if (properties == null || properties.Count == 0) return null;

            var result = new Dictionary<string, SessionProperty>();
            foreach (var pair in properties) result[pair.Key] = pair.Value;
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
