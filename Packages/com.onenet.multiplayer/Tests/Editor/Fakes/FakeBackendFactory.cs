namespace OneNet.Tests
{
    internal sealed class FakeBackendFactory : IBackendFactory
    {
        public FakeBackendFactory(string id, int priority, bool available = true,
            BackendCapabilities capabilities = BackendCapabilities.SharedMode)
        {
            Id = id;
            DisplayName = "Fake " + id;
            Priority = priority;
            IsAvailable = available;
            Capabilities = capabilities;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public int Priority { get; }
        public BackendCapabilities Capabilities { get; }
        public bool IsAvailable { get; }

        public FakeBackend LastCreated { get; private set; }

        public INetworkBackend Create() => LastCreated = new FakeBackend(Id, Capabilities);
    }
}
