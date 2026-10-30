using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class VoiceOptions
    {
        [Tooltip("Needs a voice backend installed (Photon Voice, Vivox, ...).")]
        [SerializeField] internal bool enabled;

        [Tooltip("Connect voice automatically once the session is up.")]
        [SerializeField] internal bool autoConnect = true;

        [SerializeField] internal bool muteOnStart;
        [SerializeField] internal VoiceMode mode = VoiceMode.VoiceActivation;

        public bool Enabled => enabled;
        public bool AutoConnect => autoConnect;
        public bool MuteOnStart => muteOnStart;
        public VoiceMode Mode => mode;
    }
}
