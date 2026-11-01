using System;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    public interface INetworkBackend : IDisposable
    {
        string Id { get; }
        BackendCapabilities Capabilities { get; }
        object Native { get; }

        bool IsConnected { get; }
        bool IsHost { get; }
        int LocalPlayerId { get; }
        string SessionName { get; }

        event Action<int> PlayerJoined;
        event Action<int> PlayerLeft;
        event Action<DisconnectReason, string> Disconnected;
        event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken);
        Task StopAsync();

        void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery);
        void Poll(float deltaTime);
    }
}
