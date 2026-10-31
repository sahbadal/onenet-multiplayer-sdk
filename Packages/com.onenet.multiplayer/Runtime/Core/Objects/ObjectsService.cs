using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OneNet
{
    internal sealed class ObjectsService : IObjects, IOneNetModule
    {
        public const int ModuleOrder = -550;
        public const uint SceneIdFlag = 0x40000000;
        public const int MaxSpawnerId = 0x3FF;

        private const int SpawnerShift = 20;
        private const uint CounterMask = 0xFFFFF;
        private const uint SceneHashMask = 0x3FFFFFFF;

        private enum MessageType : byte
        {
            Spawn = 1,
            Despawn = 2,
            OwnerChanged = 3,
            OwnerSync = 4,
            OwnershipRequest = 5
        }

        private static readonly ModuleLog Log = new ModuleLog("Objects");

        private readonly Dictionary<uint, NetworkEntity> _entities = new Dictionary<uint, NetworkEntity>();
        private readonly Dictionary<uint, GameObject> _prefabs = new Dictionary<uint, GameObject>();

        private ISession _session;
        private MessageRouter _router;
        private uint _nextCounter = 1;

        internal Func<IEnumerable<NetworkEntity>> SceneEntitiesProvider { get; set; } = FindSceneEntities;

        public int Order => ModuleOrder;
        public IReadOnlyCollection<NetworkEntity> All => _entities.Values;

        public event Action<NetworkEntity> Spawned;
        public event Action<NetworkEntity> Despawned;
        public event Action<NetworkEntity, int> OwnerChanged;

        private bool IsInSession => _session != null && _session.IsConnected;

        internal int LocalPlayerId => IsInSession ? _session.LocalPlayerId : PlayerIds.None;

        // The lowest player id in the session owns everything without an explicit owner.
        // Every client can compute this from its own player list, so no host lookup is needed.
        internal int AuthorityId
        {
            get
            {
                if (!IsInSession) return PlayerIds.None;

                int authority = _session.LocalPlayerId;
                foreach (int playerId in _session.Players)
                    if (authority == PlayerIds.None || playerId < authority) authority = playerId;
                return authority;
            }
        }

        public void Initialize(OneNetContext context)
        {
            BuildPrefabTable(context.Settings.Objects);

            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Objects, OnMessage);

            if (context.Services.TryGet(out _session))
            {
                _session.Joined += OnJoined;
                _session.Reconnected += OnJoined;
                _session.PlayerJoined += OnPlayerJoined;
                _session.PlayerLeft += OnPlayerLeft;
                _session.Left += OnLeft;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            context.Services.Register<IObjects>(this);
        }

        public void Shutdown()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (_session != null)
            {
                _session.Joined -= OnJoined;
                _session.Reconnected -= OnJoined;
                _session.PlayerJoined -= OnPlayerJoined;
                _session.PlayerLeft -= OnPlayerLeft;
                _session.Left -= OnLeft;
            }

            ClearAll();
            _session = null;
            _router = null;
            _prefabs.Clear();
        }

        public bool TryGet(uint networkId, out NetworkEntity entity) =>
            _entities.TryGetValue(networkId, out entity) && entity != null;

        public Result<NetworkEntity> Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return OneNetErrors.Core.InvalidArgument.With("Prefab is null.");
            if (!IsInSession) return OneNetErrors.Session.NotInSession;

            uint prefabId = PrefabIdOf(prefab.name);
            if (!_prefabs.TryGetValue(prefabId, out var registered))
                return OneNetErrors.Objects.PrefabNotRegistered.With(prefab.name);

            int localId = _session.LocalPlayerId;
            if (localId < 0 || localId > MaxSpawnerId)
                return OneNetErrors.Core.InvalidArgument.With($"Player id {localId} cannot spawn objects.");

            uint networkId = ((uint)localId << SpawnerShift) | (_nextCounter++ & CounterMask);
            var entity = CreateInstance(registered, prefabId, networkId, localId, position, rotation);
            if (entity == null) return OneNetErrors.Core.Unknown.With($"Could not instantiate {prefab.name}.");

            SendSpawn(entity, MessageTarget.Others, PlayerIds.None);
            return Result<NetworkEntity>.Ok(entity);
        }

        public Result Despawn(NetworkEntity entity)
        {
            if (!IsKnown(entity)) return OneNetErrors.Objects.UnknownObject;
            if (!entity.IsMine) return OneNetErrors.Objects.NotOwner;

            Send(BeginMessage(MessageType.Despawn, entity.NetworkId), MessageTarget.Others);
            RemoveLocal(entity, true);
            return Result.Ok();
        }

        public Result RequestOwnership(NetworkEntity entity)
        {
            if (!IsKnown(entity)) return OneNetErrors.Objects.UnknownObject;
            if (entity.IsMine) return Result.Ok();
            if (!entity.AllowOwnershipRequests) return OneNetErrors.Objects.OwnershipDenied;

            int owner = entity.OwnerId;
            if (owner == PlayerIds.None) return OneNetErrors.Session.NotInSession;

            Send(BeginMessage(MessageType.OwnershipRequest, entity.NetworkId), MessageTarget.Player, owner);
            return Result.Ok();
        }

        public Result TransferOwnership(NetworkEntity entity, int playerId)
        {
            if (!IsKnown(entity)) return OneNetErrors.Objects.UnknownObject;
            if (!entity.IsMine) return OneNetErrors.Objects.NotOwner;
            if (!IsPlayerInSession(playerId)) return OneNetErrors.Player.UnknownPlayer.With(playerId.ToString());
            if (playerId == entity.OwnerId) return Result.Ok();

            ApplyOwner(entity, playerId);

            var writer = BeginMessage(MessageType.OwnerChanged, entity.NetworkId);
            writer?.WriteInt(playerId);
            Send(writer, MessageTarget.Others);
            return Result.Ok();
        }

        internal void HandleDestroyed(NetworkEntity entity)
        {
            if (!_entities.TryGetValue(entity.NetworkId, out var current) || !ReferenceEquals(current, entity)) return;

            _entities.Remove(entity.NetworkId);
            if (!entity.IsSceneObject && entity.IsMine && IsInSession)
                Send(BeginMessage(MessageType.Despawn, entity.NetworkId), MessageTarget.Others);

            SafeEvents.Invoke(Despawned, entity);
            entity.Release();
        }

        internal static uint ComputeSceneId(Transform target)
        {
            var path = new StringBuilder();
            for (var current = target; current != null; current = current.parent)
                path.Insert(0, $"/{current.name}[{current.GetSiblingIndex()}]");
            path.Insert(0, target.gameObject.scene.name);

            return (Fnv1a(path.ToString()) & SceneHashMask) | SceneIdFlag;
        }

        internal static uint PrefabIdOf(string prefabName) => Fnv1a(prefabName);

        private void OnJoined()
        {
            RegisterSceneEntities();
            RefreshAuthority();
        }

        private void OnPlayerJoined(int playerId)
        {
            if (!IsInSession) return;

            RefreshAuthority();
            if (playerId != _session.LocalPlayerId) SendStateTo(playerId);
        }

        private void OnPlayerLeft(int playerId)
        {
            foreach (var entity in new List<NetworkEntity>(_entities.Values))
            {
                if (entity == null || entity.ExplicitOwner != playerId) continue;

                if (!entity.IsSceneObject && entity.DestroyWithOwner) RemoveLocal(entity, true);
                else ApplyOwner(entity, PlayerIds.None);
            }

            RefreshAuthority();
        }

        private void OnLeft(DisconnectReason reason) => ClearAll();

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsInSession) RegisterSceneEntities();
        }

        private void RegisterSceneEntities()
        {
            foreach (var entity in SceneEntitiesProvider())
            {
                if (entity == null || entity.IsSpawned) continue;

                uint networkId = ComputeSceneId(entity.transform);
                if (_entities.ContainsKey(networkId))
                {
                    Log.Warning($"Two scene objects share the path of '{entity.name}'. Give them unique names.");
                    continue;
                }

                entity.Setup(this, networkId, PlayerIds.None, 0, true);
                _entities[networkId] = entity;
                NetBehaviourDispatch.Spawned(entity.gameObject);
                SafeEvents.Invoke(Spawned, entity);
            }
        }

        private void RefreshAuthority()
        {
            foreach (var entity in new List<NetworkEntity>(_entities.Values))
                if (entity != null && entity.ExplicitOwner == PlayerIds.None) NotifyIfOwnerChanged(entity);
        }

        private void ApplyOwner(NetworkEntity entity, int ownerId)
        {
            entity.SetOwner(ownerId);
            NotifyIfOwnerChanged(entity);
        }

        private void NotifyIfOwnerChanged(NetworkEntity entity)
        {
            int current = entity.OwnerId;
            int previous = entity.NotifiedOwner;
            if (current == previous) return;

            entity.NotifiedOwner = current;
            NetBehaviourDispatch.OwnerChanged(entity.gameObject, previous, current);
            SafeEvents.Invoke(OwnerChanged, entity, previous);
        }

        private NetworkEntity CreateInstance(GameObject prefab, uint prefabId, uint networkId, int ownerId,
            Vector3 position, Quaternion rotation)
        {
            GameObject go;
            try
            {
                go = Object.Instantiate(prefab, position, rotation);
            }
            catch (Exception e)
            {
                Log.Error($"Could not instantiate {prefab.name}: {e}");
                return null;
            }

            var entity = go.GetComponent<NetworkEntity>();
            entity.Setup(this, networkId, ownerId, prefabId, false);
            _entities[networkId] = entity;

            NetBehaviourDispatch.Spawned(go);
            SafeEvents.Invoke(Spawned, entity);
            return entity;
        }

        private void RemoveLocal(NetworkEntity entity, bool destroy)
        {
            _entities.Remove(entity.NetworkId);
            var go = entity.gameObject;

            NetBehaviourDispatch.Despawned(go);
            SafeEvents.Invoke(Despawned, entity);

            // Released before Destroy so OnDestroy does not report it a second time.
            entity.Release();
            if (!destroy) return;

            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        private void ClearAll()
        {
            foreach (var entity in new List<NetworkEntity>(_entities.Values))
            {
                if (entity == null) continue;

                if (entity.IsSceneObject)
                {
                    NetBehaviourDispatch.Despawned(entity.gameObject);
                    SafeEvents.Invoke(Despawned, entity);
                    entity.Release();
                }
                else
                {
                    RemoveLocal(entity, true);
                }
            }

            _entities.Clear();
        }

        private void SendStateTo(int playerId)
        {
            foreach (var entity in _entities.Values)
            {
                if (entity == null || !entity.IsMine) continue;

                if (!entity.IsSceneObject)
                {
                    SendSpawn(entity, MessageTarget.Player, playerId);
                }
                else if (entity.ExplicitOwner != PlayerIds.None)
                {
                    var writer = BeginMessage(MessageType.OwnerSync, entity.NetworkId);
                    writer?.WriteInt(entity.ExplicitOwner);
                    Send(writer, MessageTarget.Player, playerId);
                }
            }
        }

        private void SendSpawn(NetworkEntity entity, MessageTarget target, int playerId)
        {
            var writer = BeginMessage(MessageType.Spawn, entity.NetworkId);
            if (writer == null) return;

            writer.WriteUInt(entity.PrefabId);
            writer.WriteInt(entity.ExplicitOwner);
            writer.WriteVector3(entity.transform.position);
            writer.WriteQuaternion(entity.transform.rotation);
            Send(writer, target, playerId);
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            if (!IsInSession || senderId == _session.LocalPlayerId) return;

            var type = (MessageType)reader.ReadByte();
            uint networkId = reader.ReadUInt();
            TryGet(networkId, out var entity);

            switch (type)
            {
                case MessageType.Spawn:
                    HandleSpawn(senderId, networkId, reader, entity);
                    break;

                case MessageType.Despawn:
                    if (entity != null && entity.OwnerId == senderId) RemoveLocal(entity, true);
                    break;

                case MessageType.OwnerChanged:
                {
                    int ownerId = reader.ReadInt();
                    if (entity != null && entity.OwnerId == senderId) ApplyOwner(entity, ownerId);
                    break;
                }

                case MessageType.OwnerSync:
                {
                    int ownerId = reader.ReadInt();
                    if (entity != null && ownerId == senderId) ApplyOwner(entity, ownerId);
                    break;
                }

                case MessageType.OwnershipRequest:
                    if (entity != null && entity.IsMine && entity.AllowOwnershipRequests)
                        TransferOwnership(entity, senderId);
                    break;

                default:
                    Log.Verbose($"Unknown object message {(byte)type} from player {senderId}.");
                    break;
            }
        }

        private void HandleSpawn(int senderId, uint networkId, NetReader reader, NetworkEntity existing)
        {
            uint prefabId = reader.ReadUInt();
            int ownerId = reader.ReadInt();
            var position = reader.ReadVector3();
            var rotation = reader.ReadQuaternion();

            if (existing != null) return;
            if (ownerId != senderId && ownerId != PlayerIds.None) return;

            if (!_prefabs.TryGetValue(prefabId, out var prefab))
            {
                Log.Warning(OneNetErrors.Objects.PrefabNotRegistered.With($"Prefab id {prefabId} from player {senderId}").ToString());
                return;
            }

            CreateInstance(prefab, prefabId, networkId, ownerId, position, rotation);
        }

        private NetWriter BeginMessage(MessageType type, uint networkId)
        {
            if (_router == null || !_router.IsConnected) return null;

            var writer = _router.Begin(MessageChannel.Objects);
            writer.WriteByte((byte)type);
            writer.WriteUInt(networkId);
            return writer;
        }

        private void Send(NetWriter writer, MessageTarget target, int playerId = PlayerIds.None)
        {
            if (writer == null) return;

            var result = _router.Send(writer, target, playerId, DeliveryMode.Reliable);
            if (result.IsFailure) Log.Warning(result.Error.ToString());
        }

        private void BuildPrefabTable(ObjectOptions options)
        {
            _prefabs.Clear();
            foreach (var prefab in options.Prefabs)
            {
                if (prefab == null) continue;

                if (prefab.GetComponent<NetworkEntity>() == null)
                {
                    Log.Warning(OneNetErrors.Objects.MissingEntity.With(prefab.name).ToString());
                    continue;
                }

                uint prefabId = PrefabIdOf(prefab.name);
                if (_prefabs.TryGetValue(prefabId, out var existing) && existing != prefab)
                {
                    Log.Warning($"Network prefabs '{existing.name}' and '{prefab.name}' have clashing names. Rename one.");
                    continue;
                }

                _prefabs[prefabId] = prefab;
            }
        }

        private bool IsKnown(NetworkEntity entity) =>
            entity != null && _entities.TryGetValue(entity.NetworkId, out var current) && current == entity;

        private bool IsPlayerInSession(int playerId)
        {
            if (!IsInSession) return false;
            if (playerId == _session.LocalPlayerId) return true;
            foreach (int id in _session.Players)
                if (id == playerId) return true;
            return false;
        }

        private static IEnumerable<NetworkEntity> FindSceneEntities() =>
            Object.FindObjectsByType<NetworkEntity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        private static uint Fnv1a(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return hash;
        }
    }
}
