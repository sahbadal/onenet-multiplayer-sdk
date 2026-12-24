using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class VoiceOptions
    {
        public const float MinDistance = 1f;
        public const float MaxDistanceLimit = 500f;

        [Tooltip("Needs a voice backend installed (Photon Voice, ...).")]
        [SerializeField] internal bool enabled;

        [Tooltip("Connect voice automatically once the session is up.")]
        [SerializeField] internal bool autoConnect = true;

        [SerializeField] internal bool muteOnStart;
        [SerializeField] internal VoiceMode mode = VoiceMode.VoiceActivation;

        [Tooltip("Key held to talk in Push To Talk mode. Works with the old Input Manager; with the new Input System set Multiplayer.Voice.PushToTalk from your own input code.")]
        [SerializeField] internal KeyCode pushToTalkKey = KeyCode.V;

        [Tooltip("Voice comes from the speaker's avatar and gets quieter with distance.")]
        [SerializeField] internal bool spatial;

        [Tooltip("Distance at which spatial voice can no longer be heard.")]
        [Range(MinDistance, MaxDistanceLimit)]
        [SerializeField] internal float maxDistance = 25f;

        public bool Enabled => enabled;
        public bool AutoConnect => autoConnect;
        public bool MuteOnStart => muteOnStart;
        public VoiceMode Mode => mode;
        public KeyCode PushToTalkKey => pushToTalkKey;
        public bool Spatial => spatial;
        public float MaxDistance => maxDistance;

        internal void Sanitize()
        {
            maxDistance = Mathf.Clamp(maxDistance, MinDistance, MaxDistanceLimit);
        }
    }
}
