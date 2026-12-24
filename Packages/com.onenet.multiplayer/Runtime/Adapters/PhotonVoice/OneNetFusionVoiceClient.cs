using System;
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using UnityEngine;

namespace OneNet.PhotonVoiceAdapter
{
    // Lets OneNet place each remote voice by OneNet player id instead of by Fusion NetworkObject.
    [AddComponentMenu("")]
    public sealed class OneNetFusionVoiceClient : FusionVoiceClient
    {
        internal Func<int, byte, object, Speaker> SpeakerFactory { get; set; }

        protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId, byte voiceId, object userData)
        {
            var speaker = SpeakerFactory?.Invoke(playerId, voiceId, userData);
            return speaker != null ? speaker : base.InstantiateSpeakerForRemoteVoice(playerId, voiceId, userData);
        }
    }
}
