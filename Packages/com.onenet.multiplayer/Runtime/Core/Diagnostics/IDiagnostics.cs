namespace OneNet
{
    public interface IDiagnostics
    {
        NetworkStats Stats { get; }
        bool IsSimulating { get; }
        bool OverlayVisible { get; set; }

        // Round-trip time in milliseconds, or -1 while unknown.
        int GetPing(int playerId);
        int AveragePing { get; }
    }
}
