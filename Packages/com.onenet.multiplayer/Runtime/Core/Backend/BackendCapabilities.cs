using System;

namespace OneNet
{
    [Flags]
    public enum BackendCapabilities
    {
        None = 0,
        SharedMode = 1 << 0,
        HostClient = 1 << 1,
        DedicatedServer = 1 << 2,
        HostMigration = 1 << 3,
        Prediction = 1 << 4,
        LagCompensation = 1 << 5,
        InterestManagement = 1 << 6,
        RoomList = 1 << 7
    }

    public static class BackendCapabilitiesExtensions
    {
        public static bool HasAll(this BackendCapabilities capabilities, BackendCapabilities required) =>
            (capabilities & required) == required;

        public static bool Supports(this BackendCapabilities capabilities, NetworkTopology topology)
        {
            switch (topology)
            {
                case NetworkTopology.Shared: return capabilities.HasAll(BackendCapabilities.SharedMode);
                case NetworkTopology.HostClient: return capabilities.HasAll(BackendCapabilities.HostClient);
                case NetworkTopology.DedicatedServer: return capabilities.HasAll(BackendCapabilities.DedicatedServer);
                default: return false;
            }
        }
    }
}
