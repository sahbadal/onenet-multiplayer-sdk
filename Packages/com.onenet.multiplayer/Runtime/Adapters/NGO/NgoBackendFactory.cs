using UnityEngine.Scripting;

namespace OneNet.Netcode
{
    [OneNetBackend]
    public sealed class NgoBackendFactory : IBackendFactory
    {
        [Preserve]
        public NgoBackendFactory()
        {
        }

        public string Id => NgoBackend.BackendId;
        public string DisplayName => "Netcode for GameObjects (host/client)";

        // Below Fusion, so "auto" keeps Fusion when both are installed.
        public int Priority => 50;
        public BackendCapabilities Capabilities => NgoBackend.SupportedCapabilities;
        public bool IsAvailable => true;

        public INetworkBackend Create() => new NgoBackend();
    }
}
