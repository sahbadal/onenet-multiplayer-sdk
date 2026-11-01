using System;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet.Tests
{
#pragma warning disable CS0067
    internal sealed class HangingBackend : INetworkBackend
    {
        public string Id => "hanging";
        public BackendCapabilities Capabilities => BackendCapabilities.SharedMode;
        public object Native => this;
        public string SessionName => null;
        public bool IsConnected => false;
        public bool IsHost => false;
        public int LocalPlayerId => PlayerIds.None;

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        public Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            var tcs = new TaskCompletionSource<Result>();
            cancellationToken.Register(() => tcs.TrySetResult(Result.Fail(OneNetErrors.Session.Cancelled)));
            return tcs.Task;
        }

        public Task StopAsync() => Task.CompletedTask;
        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery) { }
        public void Poll(float deltaTime) { }
        public void Dispose() { }
    }
#pragma warning restore CS0067
}
