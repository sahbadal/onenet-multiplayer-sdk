using UnityEngine;

namespace OneNet
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OneNet/Network Transform")]
    public sealed class NetworkTransform : MonoBehaviour
    {
        [SerializeField] private bool syncPosition = true;
        [SerializeField] private bool syncRotation = true;
        [SerializeField] private bool syncScale;

        [Tooltip("Sync local position/rotation instead of world values.")]
        [SerializeField] private bool useLocalSpace;

        [Tooltip("Remote copies snap instead of sliding when a jump is larger than this.")]
        [Min(0f)]
        [SerializeField] private float snapDistance = 5f;

        private readonly SnapshotBuffer _buffer = new SnapshotBuffer();

        private INetworkIdentity _identity;
        private SyncService _service;
        private bool _registered;
        private uint _registeredId;
        private int _lastOwner = int.MinValue;

        private TransformSnapshot _lastSent;
        private bool _hasSent;
        private bool _teleportPending;
        private double _lastSendTime = double.NegativeInfinity;
        private double _lastKeyframeTime = double.NegativeInfinity;
        private int _seenKeyframeVersion;

        public bool IsOwner => _identity != null && _identity.IsMine;

        internal SyncService ServiceOverride { get; set; }
        internal INetworkIdentity IdentityOverride { set => _identity = value; }
        internal uint NetworkId => _registeredId;
        internal int OwnerId => _identity != null ? _identity.OwnerId : PlayerIds.None;

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!IsOwner) return;

            if (useLocalSpace) transform.SetLocalPositionAndRotation(position, rotation);
            else transform.SetPositionAndRotation(position, rotation);
            _teleportPending = true;
        }

        private void OnDisable() => Unregister();

        private void LateUpdate() => Step(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime);

        internal void Step(double now, float deltaTime)
        {
            if (!EnsureRegistered()) return;

            int owner = OwnerId;
            if (owner != _lastOwner)
            {
                // A new owner has its own clock, so old snapshots and send state no longer apply.
                _lastOwner = owner;
                _buffer.Clear();
                _hasSent = false;
                _lastKeyframeTime = double.NegativeInfinity;
            }

            if (IsOwner) Capture(now);
            else Apply(deltaTime);
        }

        internal void Receive(in TransformSnapshot snapshot) => _buffer.Add(snapshot);

        private bool EnsureRegistered()
        {
            if (_identity == null) _identity = GetComponent<INetworkIdentity>();

            var service = ServiceOverride;
            if (service == null) Multiplayer.TryGetService(out service);

            if (_identity == null || service == null || !_identity.IsSpawned)
            {
                Unregister();
                return false;
            }

            if (_registered && service == _service && _registeredId == _identity.NetworkId) return true;

            Unregister();
            _service = service;
            _registeredId = _identity.NetworkId;
            _service.Register(this);
            _registered = true;
            _buffer.Clear();
            _hasSent = false;
            return true;
        }

        private void Unregister()
        {
            if (!_registered) return;
            _service?.Unregister(this);
            _registered = false;
            _service = null;
        }

        private void Capture(double now)
        {
            var options = _service.Options;
            if (now - _lastSendTime < 1.0 / options.SendRate) return;

            var current = Read(now);
            bool keyframeDue = now - _lastKeyframeTime >= options.KeyframeInterval ||
                               _seenKeyframeVersion != _service.KeyframeVersion;

            if (!_teleportPending && !keyframeDue && _hasSent && !HasChanged(_lastSent, current, options)) return;

            if (_teleportPending) current.Flags |= TransformSnapshot.IsTeleport;

            _service.Submit(_registeredId, current);
            _lastSent = current;
            _hasSent = true;
            _lastSendTime = now;
            _teleportPending = false;

            if (keyframeDue)
            {
                _lastKeyframeTime = now;
                _seenKeyframeVersion = _service.KeyframeVersion;
            }
        }

        private void Apply(float deltaTime)
        {
            if (!_buffer.TrySample(deltaTime, _service.Options.InterpolationDelay, snapDistance, out var pose)) return;

            if (syncPosition && pose.Has(TransformSnapshot.HasPosition))
            {
                if (useLocalSpace) transform.localPosition = pose.Position;
                else transform.position = pose.Position;
            }

            if (syncRotation && pose.Has(TransformSnapshot.HasRotation))
            {
                if (useLocalSpace) transform.localRotation = pose.Rotation;
                else transform.rotation = pose.Rotation;
            }

            if (syncScale && pose.Has(TransformSnapshot.HasScale))
                transform.localScale = pose.Scale;
        }

        private TransformSnapshot Read(double now)
        {
            var snapshot = new TransformSnapshot { Time = now };

            if (syncPosition)
            {
                snapshot.Flags |= TransformSnapshot.HasPosition;
                snapshot.Position = useLocalSpace ? transform.localPosition : transform.position;
            }

            if (syncRotation)
            {
                snapshot.Flags |= TransformSnapshot.HasRotation;
                snapshot.Rotation = useLocalSpace ? transform.localRotation : transform.rotation;
            }

            if (syncScale)
            {
                snapshot.Flags |= TransformSnapshot.HasScale;
                snapshot.Scale = transform.localScale;
            }

            return snapshot;
        }

        private static bool HasChanged(in TransformSnapshot previous, in TransformSnapshot current, SyncOptions options)
        {
            float positionThreshold = options.PositionThreshold;
            if ((current.Position - previous.Position).sqrMagnitude > positionThreshold * positionThreshold) return true;
            if (Quaternion.Angle(current.Rotation, previous.Rotation) > options.RotationThreshold) return true;
            return (current.Scale - previous.Scale).sqrMagnitude > positionThreshold * positionThreshold;
        }
    }
}
