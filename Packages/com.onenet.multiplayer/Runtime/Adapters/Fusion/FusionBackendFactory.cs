using Fusion.Photon.Realtime;
using UnityEngine.Scripting;

namespace OneNet.PhotonFusion
{
    [OneNetBackend]
    [Preserve]
    public sealed class FusionBackendFactory : IBackendFactory
    {
        [Preserve]
        public FusionBackendFactory()
        {
        }

        public string Id => FusionBackend.BackendId;
        public string DisplayName => "Photon Fusion 2 (Shared)";
        public int Priority => 100;
        public BackendCapabilities Capabilities => FusionBackend.SupportedCapabilities;

        // Without an App ID, "auto" falls back to the next backend instead of failing at join time.
        public bool IsAvailable
        {
            get
            {
                try
                {
                    var settings = PhotonAppSettings.Global;
                    return settings != null && !string.IsNullOrEmpty(settings.AppSettings.AppIdFusion);
                }
                catch
                {
                    return false;
                }
            }
        }

        public INetworkBackend Create() => new FusionBackend();
    }
}
