using System;
using System.Collections.Generic;
using System.Linq;

namespace OneNet.Transport.Local
{
    internal sealed class LocalRoom
    {
        private readonly LocalHub _hub;
        private readonly List<Member> _members = new List<Member>();
        private int _nextPlayerId = 1;

        public string Name { get; }
        public int MaxPlayers { get; }
        public bool IsOpen { get; }
        public bool IsVisible { get; }
        public IReadOnlyDictionary<string, string> Properties { get; }
        public int HostId { get; private set; } = PlayerIds.None;

        public int PlayerCount => _members.Count;
        public bool IsFull => _members.Count >= MaxPlayers;

        public LocalRoom(LocalHub hub, SessionStartArgs args)
        {
            _hub = hub;
            Name = args.SessionName;
            MaxPlayers = Math.Max(1, args.MaxPlayers);
            IsOpen = args.IsOpen;
            IsVisible = args.IsVisible;
            Properties = new Dictionary<string, string>(args.Properties, StringComparer.Ordinal);
        }

        public RoomInfo ToInfo() => new RoomInfo(Name, PlayerCount, MaxPlayers, IsOpen, Properties);

        public int Join(LocalBackend backend)
        {
            int id = _nextPlayerId++;

            foreach (var member in _members)
                member.Backend.EnqueuePlayerJoined(id);

            _members.Add(new Member(id, backend));
            if (HostId == PlayerIds.None) HostId = id;

            // The new player learns about everyone, including itself.
            foreach (var member in _members)
                backend.EnqueuePlayerJoined(member.Id);

            _hub.NotifyChanged();
            return id;
        }

        public void Leave(LocalBackend backend, int playerId)
        {
            int index = _members.FindIndex(member => member.Backend == backend);
            if (index < 0) return;
            _members.RemoveAt(index);

            if (_members.Count == 0)
            {
                _hub.Remove(this);
                return;
            }

            if (HostId == playerId) HostId = _members.Min(member => member.Id);

            foreach (var member in _members)
                member.Backend.EnqueuePlayerLeft(playerId);

            _hub.NotifyChanged();
        }

        public void Route(int senderId, MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            // Copy once so the sender can reuse its buffer right after Send.
            var copy = new byte[payload.Count];
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, copy, 0, payload.Count);
            var data = new ArraySegment<byte>(copy);

            foreach (var member in _members)
            {
                if (ShouldReceive(member.Id, senderId, target, playerId))
                    member.Backend.EnqueueMessage(senderId, data, delivery);
            }
        }

        private bool ShouldReceive(int memberId, int senderId, MessageTarget target, int playerId)
        {
            switch (target)
            {
                case MessageTarget.All: return true;
                case MessageTarget.Others: return memberId != senderId;
                case MessageTarget.Host: return memberId == HostId;
                case MessageTarget.Player: return memberId == playerId;
                default: return false;
            }
        }

        private readonly struct Member
        {
            public readonly int Id;
            public readonly LocalBackend Backend;

            public Member(int id, LocalBackend backend)
            {
                Id = id;
                Backend = backend;
            }
        }
    }
}
