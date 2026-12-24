namespace OneNet
{
    public interface IDiagnostics
    {
        NetworkStats Stats { get; }

        // Null in release builds.
        NetworkSimulation Simulation { get; }
        bool IsSimulating { get; }
        bool OverlayVisible { get; set; }

        // Player-to-player round-trip time in milliseconds, or -1 while unknown.
        int GetPing(int playerId);
        int AveragePing { get; }

        // Round-trip time to the backend's server or relay in milliseconds, or -1 if the backend can't tell.
        int ServerPing { get; }
    }
}
