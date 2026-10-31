using UnityEngine;

namespace OneNet
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OneNet/Network Entity")]
    public sealed class NetworkEntity : MonoBehaviour, INetworkIdentity
    {
        [Tooltip("Destroy this object on every client when its owner leaves. Otherwise the session authority takes it over.")]
        [SerializeField] internal bool destroyWithOwner = true;

        [Tooltip("Let other players take ownership with RequestOwnership.")]
        [SerializeField] internal bool allowOwnershipRequests = true;

        private ObjectsService _service;
        private int _explicitOwner = PlayerIds.None;

        public uint NetworkId { get; private set; }
        public bool IsSpawned => _service != null;
        public bool IsSceneObject { get; private set; }
        public bool DestroyWithOwner => destroyWithOwner;
        public bool AllowOwnershipRequests => allowOwnershipRequests;

        public int OwnerId
        {
            get
            {
                if (_service == null) return PlayerIds.None;
                return _explicitOwner != PlayerIds.None ? _explicitOwner : _service.AuthorityId;
            }
        }

        public bool IsMine
        {
            get
            {
                if (_service == null) return false;
                int localId = _service.LocalPlayerId;
                return localId != PlayerIds.None && OwnerId == localId;
            }
        }

        internal uint PrefabId { get; private set; }
        internal int ExplicitOwner => _explicitOwner;
        internal int NotifiedOwner { get; set; }

        public Result Despawn() =>
            _service != null ? _service.Despawn(this) : Result.Fail(OneNetErrors.Objects.UnknownObject);

        public Result RequestOwnership() =>
            _service != null ? _service.RequestOwnership(this) : Result.Fail(OneNetErrors.Objects.UnknownObject);

        public Result TransferOwnership(int playerId) =>
            _service != null ? _service.TransferOwnership(this, playerId) : Result.Fail(OneNetErrors.Objects.UnknownObject);

        internal void Setup(ObjectsService service, uint networkId, int ownerId, uint prefabId, bool isSceneObject)
        {
            _service = service;
            NetworkId = networkId;
            _explicitOwner = ownerId;
            PrefabId = prefabId;
            IsSceneObject = isSceneObject;
            NotifiedOwner = OwnerId;
        }

        internal void SetOwner(int ownerId) => _explicitOwner = ownerId;

        internal void Release()
        {
            _service = null;
            NetworkId = 0;
            PrefabId = 0;
            _explicitOwner = PlayerIds.None;
            NotifiedOwner = PlayerIds.None;
        }

        private void OnDestroy() => _service?.HandleDestroyed(this);
    }
}
