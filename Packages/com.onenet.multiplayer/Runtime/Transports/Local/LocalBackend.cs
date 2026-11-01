using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet.Transport.Local
{
    public sealed class LocalBackend : INetworkBackend, IRoomListBackend
    {
        public const BackendCapabilities SupportedCapabilities =
            BackendCapabilities.SharedMode |
            BackendCapabilities.HostClient |
            BackendCapabilities.HostMigration |
            BackendCapabilities.RoomList;

        private static readonly ModuleLog Log = new ModuleLog("Local");

        private readonly LocalHub _hub;
        private readonly Queue<Action> _inbox = new Queue<Action>();
        private LocalRoom _room;

        internal LocalBackend(LocalHub hub)
        {
            _hub = hub ?? throw new ArgumentNullException(nameof(hub));
        }

        public string Id => LocalTransportInfo.Id;
        public BackendCapabilities Capabilities => SupportedCapabilities;
        public object Native => this;

        public bool IsConnected => _room != null;
        public bool IsHost => _room != null && _room.HostId == LocalPlayerId;
        public int LocalPlayerId { get; private set; } = PlayerIds.None;
        public string SessionName => _room?.Name;
        public string RoomName => _room?.Name;
        public bool IsBrowsing { get; private set; }

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;
        public event Action<IReadOnlyList<RoomInfo>> RoomListUpdated;

        public Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (cancellationToken.IsCancellationRequested) return Done(OneNetErrors.Session.Cancelled);
            if (IsConnected) return Done(OneNetErrors.Session.AlreadyActive);
            if (!Capabilities.Supports(args.Topology))
                return Done(OneNetErrors.Core.NotSupported.With($"Local backend does not support {args.Topology}."));

            StopBrowsing();

            var opened = _hub.Open(args);
            if (opened.IsFailure) return Done(opened.Error);

            _room = opened.Value;
            LocalPlayerId = _room.Join(this);
            return Task.FromResult(Result.Ok());
        }

        public Task StopAsync()
        {
            if (!IsConnected) return Task.CompletedTask;

            LeaveRoom();
            Disconnected?.Invoke(DisconnectReason.Requested, null);
            return Task.CompletedTask;
        }

        public Task<Result> StartBrowsingAsync(string region, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Done(OneNetErrors.Session.Cancelled);
            if (IsConnected) return Done(OneNetErrors.Session.AlreadyActive);

            if (!IsBrowsing)
            {
                IsBrowsing = true;
                _hub.Changed += OnHubChanged;
            }

            OnHubChanged();
            return Task.FromResult(Result.Ok());
        }

        public Task StopBrowsingAsync()
        {
            StopBrowsing();
            return Task.CompletedTask;
        }

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery)
        {
            if (!IsConnected) return;
            _room.Route(LocalPlayerId, target, playerId, payload, delivery);
        }

        public void Poll(float deltaTime)
        {
            // Snapshot the count so handlers that send messages can't extend this poll forever.
            int count = _inbox.Count;
            for (int i = 0; i < count && _inbox.Count > 0; i++)
            {
                var action = _inbox.Dequeue();
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Log.Error($"Event handler threw: {e}");
                }
            }
        }

        public void Dispose()
        {
            StopBrowsing();
            if (IsConnected) LeaveRoom();
        }

        internal void SimulateDisconnect(DisconnectReason reason)
        {
            if (!IsConnected) return;

            LeaveRoom();
            Disconnected?.Invoke(reason, "Simulated");
        }

        internal void EnqueuePlayerJoined(int playerId) =>
            _inbox.Enqueue(() => PlayerJoined?.Invoke(playerId));

        internal void EnqueuePlayerLeft(int playerId) =>
            _inbox.Enqueue(() => PlayerLeft?.Invoke(playerId));

        internal void EnqueueMessage(int senderId, ArraySegment<byte> data, DeliveryMode delivery) =>
            _inbox.Enqueue(() => MessageReceived?.Invoke(senderId, data, delivery));

        private void OnHubChanged()
        {
            var rooms = _hub.ListRooms();
            _inbox.Enqueue(() =>
            {
                if (IsBrowsing) RoomListUpdated?.Invoke(rooms);
            });
        }

        private void StopBrowsing()
        {
            if (!IsBrowsing) return;
            IsBrowsing = false;
            _hub.Changed -= OnHubChanged;
        }

        private void LeaveRoom()
        {
            var room = _room;
            int playerId = LocalPlayerId;

            _room = null;
            LocalPlayerId = PlayerIds.None;
            _inbox.Clear();

            room.Leave(this, playerId);
        }

        private static Task<Result> Done(OneNetError error) => Task.FromResult(Result.Fail(error));
    }
}
