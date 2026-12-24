using System;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    public interface IVoiceBackend : IDisposable
    {
        string Id { get; }
        bool IsConnected { get; }

        // Sending the local microphone.
        bool Transmit { get; set; }

        // Only send while the microphone hears speech.
        bool VoiceDetection { get; set; }

        bool IsLocalTalking { get; }

        event Action<string> Disconnected;

        Task<Result> ConnectAsync(VoiceConnectArgs args, CancellationToken cancellationToken);
        Task DisconnectAsync();

        bool IsPlayerTalking(int playerId);

        // 0 is silent, 1 is full volume.
        void SetPlayerVolume(int playerId, float volume);

        void Poll(float deltaTime);
    }
}
