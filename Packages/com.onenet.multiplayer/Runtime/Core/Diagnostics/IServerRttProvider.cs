namespace OneNet
{
    // Optional backend feature: round-trip time to the backend's server or relay.
    public interface IServerRttProvider
    {
        // Milliseconds, or -1 while unknown.
        int ServerRttMs { get; }
    }
}
