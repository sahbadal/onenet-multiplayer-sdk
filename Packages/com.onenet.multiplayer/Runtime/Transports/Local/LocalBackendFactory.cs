using UnityEngine.Scripting;

namespace OneNet.Transport.Local
{
    [OneNetBackend]
    [Preserve]
    public sealed class LocalBackendFactory : IBackendFactory
    {
        [Preserve]
        public LocalBackendFactory()
        {
        }

        public string Id => LocalTransportInfo.Id;
        public string DisplayName => LocalTransportInfo.DisplayName;

        // Lowest priority: used only when no real backend is installed.
        public int Priority => 0;

        public BackendCapabilities Capabilities => LocalBackend.SupportedCapabilities;
        public bool IsAvailable => true;

        public INetworkBackend Create() => new LocalBackend(LocalHub.Shared);
    }
}
