using System.Collections.Generic;

namespace OneNet
{
    internal sealed class SyncService : IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -500;
        public const int MaxEntriesPerMessage = 24;
        private const uint MaxEntriesAccepted = 256;

        private enum MessageType : byte
        {
            Transforms = 1
        }

        private readonly struct Pending
        {
            public readonly uint NetworkId;
            public readonly TransformSnapshot Snapshot;

            public Pending(uint networkId, TransformSnapshot snapshot)
            {
                NetworkId = networkId;
                Snapshot = snapshot;
            }
        }

        private static readonly ModuleLog Log = new ModuleLog("Sync");

        private readonly Dictionary<uint, NetworkTransform> _transforms = new Dictionary<uint, NetworkTransform>();
        private readonly List<Pending> _pending = new List<Pending>();

        private MessageRouter _router;
        private IPlayers _players;

        public int Order => ModuleOrder;
        public SyncOptions Options { get; private set; }
        public int KeyframeVersion { get; private set; }
        public int PendingCount => _pending.Count;
        public bool CanSend => _router != null && _router.IsConnected;

        public void Initialize(OneNetContext context)
        {
            Options = context.Settings.Sync;

            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Sync, OnMessage);

            if (context.Services.TryGet(out _players))
                _players.PlayerJoined += OnPlayerJoined;

            context.Services.Register(this);
        }

        public void Shutdown()
        {
            if (_players != null) _players.PlayerJoined -= OnPlayerJoined;
            _players = null;
            _router = null;
            _transforms.Clear();
            _pending.Clear();
        }

        public void Register(NetworkTransform networkTransform) =>
            _transforms[networkTransform.NetworkId] = networkTransform;

        public void Unregister(NetworkTransform networkTransform)
        {
            if (_transforms.TryGetValue(networkTransform.NetworkId, out var current) && current == networkTransform)
                _transforms.Remove(networkTransform.NetworkId);
        }

        public void Submit(uint networkId, in TransformSnapshot snapshot) =>
            _pending.Add(new Pending(networkId, snapshot));

        public void Tick(float deltaTime)
        {
            if (_pending.Count == 0) return;
            if (!CanSend)
            {
                _pending.Clear();
                return;
            }

            for (int start = 0; start < _pending.Count; start += MaxEntriesPerMessage)
            {
                int count = System.Math.Min(MaxEntriesPerMessage, _pending.Count - start);
                var writer = _router.Begin(MessageChannel.Sync);
                writer.WriteByte((byte)MessageType.Transforms);
                writer.WriteUInt((uint)count);

                for (int i = start; i < start + count; i++)
                    Write(writer, _pending[i]);

                var result = _router.Send(writer, MessageTarget.Others, PlayerIds.None, DeliveryMode.Unreliable);
                if (result.IsFailure) Log.Verbose(result.Error.ToString());
            }

            _pending.Clear();
        }

        private static void Write(NetWriter writer, in Pending entry)
        {
            var s = entry.Snapshot;
            writer.WriteUInt(entry.NetworkId);
            writer.WriteDouble(s.Time);
            writer.WriteByte(s.Flags);
            if (s.Has(TransformSnapshot.HasPosition)) writer.WriteVector3(s.Position);
            if (s.Has(TransformSnapshot.HasRotation)) writer.WriteQuaternion(s.Rotation);
            if (s.Has(TransformSnapshot.HasScale)) writer.WriteVector3(s.Scale);
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            if ((MessageType)reader.ReadByte() != MessageType.Transforms) return;

            uint count = reader.ReadUInt();
            if (count > MaxEntriesAccepted) throw new NetReadException($"Too many transforms in one message ({count}).");

            for (int i = 0; i < count; i++)
            {
                uint networkId = reader.ReadUInt();
                var snapshot = new TransformSnapshot { Time = reader.ReadDouble(), Flags = reader.ReadByte() };
                if (snapshot.Has(TransformSnapshot.HasPosition)) snapshot.Position = reader.ReadVector3();
                if (snapshot.Has(TransformSnapshot.HasRotation)) snapshot.Rotation = reader.ReadQuaternion();
                if (snapshot.Has(TransformSnapshot.HasScale)) snapshot.Scale = reader.ReadVector3();

                // Only the owner may move an object; anything else is ignored.
                if (_transforms.TryGetValue(networkId, out var target) && target.OwnerId == senderId)
                    target.Receive(snapshot);
            }
        }

        private void OnPlayerJoined(PlayerInfo player)
        {
            if (!player.IsLocal) KeyframeVersion++;
        }
    }
}
