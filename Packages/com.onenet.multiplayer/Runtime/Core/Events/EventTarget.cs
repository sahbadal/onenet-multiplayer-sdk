namespace OneNet
{
    public readonly struct EventTarget
    {
        private EventTarget(MessageTarget kind, int playerId)
        {
            Kind = kind;
            PlayerId = playerId;
        }

        public MessageTarget Kind { get; }
        public int PlayerId { get; }

        public static EventTarget All => new EventTarget(MessageTarget.All, PlayerIds.None);
        public static EventTarget Others => new EventTarget(MessageTarget.Others, PlayerIds.None);
        public static EventTarget Host => new EventTarget(MessageTarget.Host, PlayerIds.None);
        public static EventTarget Player(int playerId) => new EventTarget(MessageTarget.Player, playerId);

        public override string ToString() => Kind == MessageTarget.Player ? $"Player({PlayerId})" : Kind.ToString();
    }
}
