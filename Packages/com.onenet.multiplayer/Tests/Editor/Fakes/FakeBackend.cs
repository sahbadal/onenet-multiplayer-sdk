using System;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet.Tests
{
#pragma warning disable CS0067
    internal sealed class FakeBackend : INetworkBackend
    {
        public FakeBackend(string id, BackendCapabilities capabilities)
        {
            Id = id;
            Capabilities = capabilities;
        }

        public string Id { get; }
        public BackendCapabilities Capabilities { get; }
        public object Native => this;
        public string SessionName => IsConnected ? "fake" : null;

        public bool IsConnected { get; private set; }
        public bool IsHost { get; private set; }
        public int LocalPlayerId { get; private set; } = PlayerIds.None;

        public float PolledTime { get; private set; }
        public bool Disposed { get; private set; }

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        public Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            IsConnected = true;
            IsHost = true;
            LocalPlayerId = 1;
            return Task.FromResult(Result.Ok());
        }

        public Task StopAsync()
        {
            IsConnected = false;
            IsHost = false;
            LocalPlayerId = PlayerIds.None;
            return Task.CompletedTask;
        }

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery) { }

        public void Poll(float deltaTime) => PolledTime += deltaTime;

        public void Dispose() => Disposed = true;
    }
#pragma warning restore CS0067
}
