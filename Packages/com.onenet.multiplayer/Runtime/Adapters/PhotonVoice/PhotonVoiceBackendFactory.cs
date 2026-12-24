using Fusion.Photon.Realtime;
using UnityEngine.Scripting;

namespace OneNet.PhotonVoiceAdapter
{
    [OneNetVoiceBackend]
    public sealed class PhotonVoiceBackendFactory : IVoiceBackendFactory
    {
        [Preserve]
        public PhotonVoiceBackendFactory()
        {
        }

        public string Id => PhotonVoiceBackend.BackendId;
        public string DisplayName => "Photon Voice (Fusion)";
        public int Priority => 100;

        public bool Supports(string networkBackendId) => networkBackendId == OneNet.PhotonFusion.FusionBackend.BackendId;

        public bool IsAvailable
        {
            get
            {
                try
                {
                    var settings = PhotonAppSettings.Global;
                    return settings != null && !string.IsNullOrEmpty(settings.AppSettings.AppIdVoice);
                }
                catch
                {
                    return false;
                }
            }
        }

        public IVoiceBackend Create() => new PhotonVoiceBackend();
    }
}
