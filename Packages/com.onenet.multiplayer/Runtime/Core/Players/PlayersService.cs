using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet
{
    internal sealed class PlayersService : IPlayers, IOneNetModule
    {
        public const int ModuleOrder = -600;
        public const int MaxNicknameLength = 32;
        public const int MaxPropertyKeyLength = 32;
        public const int MaxPropertyValueLength = 256;
        public const int MaxProperties = 32;

        private enum MessageType : byte
        {
            Snapshot = 1,
            Property = 2,
            Nickname = 3,
            Avatar = 4
        }

        private sealed class LocalProfile
        {
            public string Nickname;
            public bool WantsAvatar;
            public readonly Dictionary<string, string> Properties = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private static readonly ModuleLog Log = new ModuleLog("Players");

        private readonly SortedDictionary<int, PlayerInfo> _players = new SortedDictionary<int, PlayerInfo>();
        private readonly LocalProfile _profile = new LocalProfile();
        private readonly ISpawnPointProvider _defaultSpawnPoints = new DefaultSpawnPointProvider();

        private ISession _session;
        private MessageRouter _router;
        private PlayerOptions _options;
        private bool _joining;
        private bool _warnedMissingPrefab;

        public int Order => ModuleOrder;
        public IReadOnlyCollection<PlayerInfo> All => _players.Values;
        public PlayerInfo Local { get; private set; }
        public int Count => _players.Count;
        public ISpawnPointProvider SpawnPoints { get; set; }

        public event Action<PlayerInfo> PlayerJoined;
        public event Action<PlayerInfo> PlayerLeft;
        public event Action<PlayerInfo> PlayerUpdated;
        public event Action<PlayerInfo> AvatarSpawned;
        public event Action<PlayerInfo> AvatarDespawned;

        private bool IsInSession => _session != null && _session.IsConnected;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Player;
            _profile.WantsAvatar = _options.AutoSpawn;

            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Players, OnMessage);

            if (context.Services.TryGet(out _session))
            {
                _session.Joined += OnSessionJoined;
                _session.Reconnected += OnSessionJoined;
                _session.PlayerJoined += OnSessionPlayerJoined;
                _session.PlayerLeft += OnSessionPlayerLeft;
                _session.Left += OnSessionLeft;
            }

            context.Services.Register<IPlayers>(this);
        }

        public void Shutdown()
        {
            if (_session != null)
            {
                _session.Joined -= OnSessionJoined;
                _session.Reconnected -= OnSessionJoined;
                _session.PlayerJoined -= OnSessionPlayerJoined;
                _session.PlayerLeft -= OnSessionPlayerLeft;
                _session.Left -= OnSessionLeft;
                _session = null;
            }

            _router = null;
            foreach (var player in _players.Values) DestroyAvatar(player);
            _players.Clear();
            Local = null;
        }

        public bool TryGet(int playerId, out PlayerInfo player) => _players.TryGetValue(playerId, out player);

        public Result SetNickname(string nickname)
        {
            string value = nickname?.Trim();
            if (string.IsNullOrEmpty(value) || value.Length > MaxNicknameLength)
                return Invalid($"Nickname must be 1-{MaxNicknameLength} characters.");

            _profile.Nickname = value;
            if (Local == null) return Result.Ok();

            Local.Nickname = value;
            var writer = BeginMessage(MessageType.Nickname);
            writer?.WriteString(value);
            Send(writer, MessageTarget.Others);

            SafeEvents.Invoke(PlayerUpdated, Local);
            return Result.Ok();
        }

        public Result SetProperty(string key, string value)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxPropertyKeyLength)
                return Invalid($"Property key must be 1-{MaxPropertyKeyLength} characters.");
            if (value != null && value.Length > MaxPropertyValueLength)
                return Invalid($"Property value must be at most {MaxPropertyValueLength} characters.");

            var properties = _profile.Properties;
            if (value == null)
            {
                properties.Remove(key);
            }
            else
            {
                if (!properties.ContainsKey(key) && properties.Count >= MaxProperties)
                    return Invalid($"A player can have at most {MaxProperties} properties.");
                properties[key] = value;
            }

            if (Local == null) return Result.Ok();

            var writer = BeginMessage(MessageType.Property);
            writer?.WriteString(key);
            writer?.WriteString(value);
            Send(writer, MessageTarget.Others);

            SafeEvents.Invoke(PlayerUpdated, Local);
            return Result.Ok();
        }

        public Result SpawnLocalAvatar() => SetLocalAvatar(true);

        public Result DespawnLocalAvatar() => SetLocalAvatar(false);

        private Result SetLocalAvatar(bool wanted)
        {
            _profile.WantsAvatar = wanted;
            if (Local == null) return Result.Ok();

            Local.WantsAvatar = wanted;
            UpdateAvatar(Local);

            var writer = BeginMessage(MessageType.Avatar);
            writer?.WriteBool(wanted);
            Send(writer, MessageTarget.Others);
            return Result.Ok();
        }

        private void OnSessionJoined()
        {
            RemoveAll();

            int localId = _session.LocalPlayerId;
            _joining = true;
            try
            {
                // The local player shares the profile dictionary, so changes survive reconnects.
                Local = new PlayerInfo(localId, true, _profile.Nickname ?? DefaultNickname(localId), _profile.Properties)
                {
                    WantsAvatar = _profile.WantsAvatar
                };
                AddPlayer(Local);

                foreach (int playerId in new List<int>(_session.Players))
                    if (playerId != localId) EnsureRemote(playerId);
            }
            finally
            {
                _joining = false;
            }

            SendSnapshot(MessageTarget.Others, PlayerIds.None);
            Log.Info($"Local player is {Local}");
        }

        private void OnSessionPlayerJoined(int playerId)
        {
            if (!IsInSession || Local == null || playerId == Local.Id) return;
            EnsureRemote(playerId);
        }

        private void OnSessionPlayerLeft(int playerId)
        {
            if (!_players.TryGetValue(playerId, out var player)) return;
            RemovePlayer(player, _options.AutoDespawn || player.IsLocal);
        }

        private void OnSessionLeft(DisconnectReason reason) => RemoveAll();

        private PlayerInfo EnsureRemote(int playerId)
        {
            if (_players.TryGetValue(playerId, out var existing)) return existing;

            var player = new PlayerInfo(playerId, false, DefaultNickname(playerId),
                new Dictionary<string, string>(StringComparer.Ordinal))
            {
                WantsAvatar = _options.AutoSpawn
            };
            AddPlayer(player);

            // While joining we broadcast one snapshot to everyone instead of one per player.
            if (!_joining) SendSnapshot(MessageTarget.Player, playerId);
            return player;
        }

        private void AddPlayer(PlayerInfo player)
        {
            _players[player.Id] = player;
            SafeEvents.Invoke(PlayerJoined, player);
            UpdateAvatar(player);
        }

        private void RemovePlayer(PlayerInfo player, bool despawn)
        {
            _players.Remove(player.Id);
            if (despawn) DestroyAvatar(player);
            if (player == Local) Local = null;
            SafeEvents.Invoke(PlayerLeft, player);
        }

        private void RemoveAll()
        {
            foreach (var player in new List<PlayerInfo>(_players.Values))
                RemovePlayer(player, true);
            Local = null;
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            if (!IsInSession || Local == null || senderId == Local.Id) return;

            var type = (MessageType)reader.ReadByte();
            var player = EnsureRemote(senderId);

            switch (type)
            {
                case MessageType.Snapshot:
                    ReadSnapshot(player, reader);
                    break;
                case MessageType.Property:
                    ApplyProperty(player, reader.ReadString(), reader.ReadString());
                    break;
                case MessageType.Nickname:
                    player.Nickname = CleanNickname(reader.ReadString(), senderId);
                    break;
                case MessageType.Avatar:
                    player.WantsAvatar = reader.ReadBool();
                    UpdateAvatar(player);
                    return;
                default:
                    Log.Verbose($"Unknown player message {(byte)type} from player {senderId}.");
                    return;
            }

            SafeEvents.Invoke(PlayerUpdated, player);
        }

        private void ReadSnapshot(PlayerInfo player, NetReader reader)
        {
            player.Nickname = CleanNickname(reader.ReadString(), player.Id);
            player.WantsAvatar = reader.ReadBool();

            uint count = reader.ReadUInt();
            if (count > MaxProperties) throw new NetReadException($"Too many player properties ({count}).");

            player.MutableProperties.Clear();
            for (int i = 0; i < count; i++)
                ApplyProperty(player, reader.ReadString(), reader.ReadString());

            UpdateAvatar(player);
        }

        private static void ApplyProperty(PlayerInfo player, string key, string value)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxPropertyKeyLength) return;

            if (value == null) player.MutableProperties.Remove(key);
            else if (value.Length <= MaxPropertyValueLength) player.MutableProperties[key] = value;
        }

        private void SendSnapshot(MessageTarget target, int playerId)
        {
            if (Local == null) return;

            var writer = BeginMessage(MessageType.Snapshot);
            if (writer == null) return;

            writer.WriteString(Local.Nickname);
            writer.WriteBool(Local.WantsAvatar);
            writer.WriteUInt((uint)Local.Properties.Count);
            foreach (var pair in Local.Properties)
            {
                writer.WriteString(pair.Key);
                writer.WriteString(pair.Value);
            }

            Send(writer, target, playerId);
        }

        private NetWriter BeginMessage(MessageType type)
        {
            if (_router == null || !_router.IsConnected) return null;

            var writer = _router.Begin(MessageChannel.Players);
            writer.WriteByte((byte)type);
            return writer;
        }

        private void Send(NetWriter writer, MessageTarget target, int playerId = PlayerIds.None)
        {
            if (writer == null) return;

            var result = _router.Send(writer, target, playerId, DeliveryMode.Reliable);
            if (result.IsFailure) Log.Warning(result.Error.ToString());
        }

        private void UpdateAvatar(PlayerInfo player)
        {
            if (player.WantsAvatar && player.Avatar == null) SpawnAvatar(player);
            else if (!player.WantsAvatar && player.Avatar != null) DestroyAvatar(player);
        }

        private void SpawnAvatar(PlayerInfo player)
        {
            var prefab = _options.PlayerPrefab;
            if (prefab == null)
            {
                if (!_warnedMissingPrefab)
                {
                    _warnedMissingPrefab = true;
                    Log.Warning(OneNetErrors.Player.PrefabMissing.ToString());
                }
                return;
            }

            Pose pose;
            try
            {
                pose = (SpawnPoints ?? _defaultSpawnPoints).GetSpawnPose(player);
            }
            catch (Exception e)
            {
                Log.Error($"Spawn point provider failed for player {player.Id}: {e}");
                pose = new Pose(Vector3.zero, Quaternion.identity);
            }

            GameObject avatar;
            try
            {
                avatar = Object.Instantiate(prefab, pose.position, pose.rotation);
            }
            catch (Exception e)
            {
                Log.Error($"Could not spawn avatar for player {player.Id}: {e}");
                return;
            }

            avatar.name = player.IsLocal ? $"Player {player.Id} (Local)" : $"Player {player.Id}";

            var marker = avatar.GetComponent<NetworkPlayer>();
            if (marker == null) marker = avatar.AddComponent<NetworkPlayer>();
            marker.Info = player;

            player.Avatar = avatar;
            NetBehaviourDispatch.Spawned(avatar);
            SafeEvents.Invoke(AvatarSpawned, player);
        }

        private void DestroyAvatar(PlayerInfo player)
        {
            var avatar = player.Avatar;
            player.Avatar = null;
            if (avatar == null) return;

            NetBehaviourDispatch.Despawned(avatar);
            if (Application.isPlaying) Object.Destroy(avatar);
            else Object.DestroyImmediate(avatar);

            SafeEvents.Invoke(AvatarDespawned, player);
        }

        private static string CleanNickname(string nickname, int playerId)
        {
            string value = nickname?.Trim();
            if (string.IsNullOrEmpty(value)) return DefaultNickname(playerId);
            return value.Length > MaxNicknameLength ? value.Substring(0, MaxNicknameLength) : value;
        }

        private static string DefaultNickname(int playerId) => $"Player {playerId}";

        private static Result Invalid(string detail) => Result.Fail(OneNetErrors.Core.InvalidArgument.With(detail));
    }
}
