using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet.Tests
{
    internal sealed class FakeVoiceBackend : IVoiceBackend
    {
        public readonly HashSet<int> TalkingPlayers = new HashSet<int>();
        public readonly Dictionary<int, float> Volumes = new Dictionary<int, float>();

        public string Id => "fake-voice";
        public bool IsConnected { get; private set; }
        public bool Transmit { get; set; }
        public bool VoiceDetection { get; set; }
        public bool IsLocalTalking { get; set; } = true;
        public VoiceConnectArgs LastArgs { get; private set; }
        public bool Disposed { get; private set; }
        public bool FailConnect { get; set; }

        public event Action<string> Disconnected;

        public Task<Result> ConnectAsync(VoiceConnectArgs args, CancellationToken cancellationToken)
        {
            LastArgs = args;
            if (FailConnect) return Task.FromResult(Result.Fail(OneNetErrors.Voice.ConnectFailed));

            IsConnected = true;
            return Task.FromResult(Result.Ok());
        }

        public Task DisconnectAsync()
        {
            IsConnected = false;
            return Task.CompletedTask;
        }

        public bool IsPlayerTalking(int playerId) => TalkingPlayers.Contains(playerId);

        public void SetPlayerVolume(int playerId, float volume) => Volumes[playerId] = volume;

        public void Poll(float deltaTime) { }

        public void SimulateDrop()
        {
            IsConnected = false;
            Disconnected?.Invoke("dropped");
        }

        public void Dispose() => Disposed = true;
    }
}
