namespace OneNet.Tests
{
    internal sealed class FakeIdentity : INetworkIdentity
    {
        public uint Id = 7;
        public int Owner = 1;
        public bool Mine;

        public uint NetworkId => Id;
        public int OwnerId => Owner;
        public bool IsMine => Mine;
        public bool IsSpawned => true;
    }
}
