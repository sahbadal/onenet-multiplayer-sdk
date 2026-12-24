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
    public sealed class FusionBackend : INetworkBackend, IRoomListBackend
    {
        public const string BackendId = "fusion";

        public const BackendCapabilities SupportedCapabilities =
            BackendCapabilities.SharedMode |
            BackendCapabilities.HostMigration |
            BackendCapabilities.RoomList;

        private const int OneNetKey = 0x4F4E4554;
        private const byte FlagHostOnly = 1;

        private static readonly ModuleLog Log = new ModuleLog("Fusion");

        private readonly Dictionary<int, PlayerRef> _players = new Dictionary<int, PlayerRef>();
        private readonly Queue<byte[]> _loopback = new Queue<byte[]>();

        private NetworkRunner _runner;
        private NetworkRunner _lobbyRunner;
        private FusionCallbacks _callbacks;
        private bool _starting;
        private bool _stopping;
        private bool _warnedUnreliable;
        private int _sendSequence;

        public string Id => BackendId;
        public BackendCapabilities Capabilities => SupportedCapabilities;
        public object Native => _runner;

        public bool IsConnected => _runner != null && _runner.IsRunning && !_starting;
        public bool IsHost => IsConnected && (_runner.IsSharedModeMasterClient || _runner.IsServer);
        public int LocalPlayerId => _runner != null && _runner.IsRunning ? _runner.LocalPlayer.PlayerId : PlayerIds.None;
        public string SessionName => IsConnected ? _runner.SessionInfo.Name : null;
        public bool IsBrowsing => _lobbyRunner != null;

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;
        public event Action<IReadOnlyList<RoomInfo>> RoomListUpdated;

        private FusionCallbacks Callbacks => _callbacks ??= new FusionCallbacks(this);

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

        internal void HandleData(NetworkRunner runner, PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (runner != _runner) return;

            // Fusion does not report the original sender in Shared mode, so the sender id travels in the key.
            key.GetInts(out int keyId, out _, out int senderId, out _);
            if (keyId != OneNetKey || data.Length < 1) return;

            byte flags = data[0];
            if ((flags & FlagHostOnly) != 0 && !IsHost) return;

            // Fusion's span is only valid during the callback, so the payload is copied.
            var payload = data.Slice(1).ToArray();
            MessageReceived?.Invoke(senderId > 0 ? senderId : sender.PlayerId, new ArraySegment<byte>(payload), DeliveryMode.Reliable);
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
            runner.RemoveCallbacks(Callbacks);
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
            // Fusion treats data with the same key as one transfer, so every message gets its own key.
            var key = ReliableKey.FromInts(OneNetKey, unchecked(++_sendSequence), LocalPlayerId);
            _runner.SendReliableDataToPlayer(player, key, packet);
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
