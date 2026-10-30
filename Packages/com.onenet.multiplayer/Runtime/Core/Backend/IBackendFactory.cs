namespace OneNet
{
    public interface IBackendFactory
    {
        string Id { get; }
        string DisplayName { get; }
        int Priority { get; }
        BackendCapabilities Capabilities { get; }
        bool IsAvailable { get; }

        INetworkBackend Create();
    }
}
