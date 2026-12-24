using System;
using System.Threading.Tasks;

namespace OneNet
{
    public interface IVoice
    {
        bool IsAvailable { get; }
        bool IsConnected { get; }
        string BackendId { get; }

        VoiceMode Mode { get; set; }
        bool IsMuted { get; set; }

        // Held state for Push To Talk mode.
        bool PushToTalk { get; set; }

        // The local player is sending voice right now.
        bool IsTalking { get; }

        event Action<bool> ConnectionChanged;
        event Action<int, bool> SpeakingChanged;

        bool IsSpeaking(int playerId);
        float GetVolume(int playerId);
        void SetVolume(int playerId, float volume);

        Task<Result> ConnectAsync();
        Task DisconnectAsync();
    }
}
