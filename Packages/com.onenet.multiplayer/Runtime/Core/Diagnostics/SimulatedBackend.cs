using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    internal sealed class SimulatedBackend : INetworkBackend, IBackendDecorator
    {
        private readonly struct Pending
        {
            public readonly double ReleaseTime;
            public readonly long Sequence;
            public readonly int SenderId;
            public readonly byte[] Data;
            public readonly DeliveryMode Delivery;

            public Pending(double releaseTime, long sequence, int senderId, byte[] data, DeliveryMode delivery)
            {
                ReleaseTime = releaseTime;
                Sequence = sequence;
                SenderId = senderId;
                Data = data;
                Delivery = delivery;
            }
        }

        private readonly INetworkBackend _inner;
        private readonly NetworkSimulation _simulation;
        private readonly Random _random;
        private readonly List<Pending> _pending = new List<Pending>();
        private readonly List<Pending> _due = new List<Pending>();

        private double _clock;
        private double _lastReliableRelease;
        private long _sequence;

        public SimulatedBackend(INetworkBackend inner, NetworkSimulation simulation, int seed)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _random = new Random(seed);

            _inner.PlayerJoined += OnPlayerJoined;
            _inner.PlayerLeft += OnPlayerLeft;
            _inner.Disconnected += OnDisconnected;
            _inner.MessageReceived += OnInnerMessage;
        }

        public INetworkBackend Inner => _inner;
        public NetworkSimulation Simulation => _simulation;
        public int PendingCount => _pending.Count;

        public string Id => _inner.Id;
        public BackendCapabilities Capabilities => _inner.Capabilities;
        public object Native => _inner.Native;
        public bool IsConnected => _inner.IsConnected;
        public bool IsHost => _inner.IsHost;
        public int LocalPlayerId => _inner.LocalPlayerId;
        public string SessionName => _inner.SessionName;

        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action<DisconnectReason, string> Disconnected;
        public event Action<int, ArraySegment<byte>, DeliveryMode> MessageReceived;

        public Task<Result> StartAsync(SessionStartArgs args, CancellationToken cancellationToken) =>
            _inner.StartAsync(args, cancellationToken);

        public Task StopAsync() => _inner.StopAsync();

        public void Send(MessageTarget target, int playerId, ArraySegment<byte> payload, DeliveryMode delivery) =>
            _inner.Send(target, playerId, payload, delivery);

        public void Poll(float deltaTime)
        {
            _clock += deltaTime;

            // When simulation was just switched off, held messages go out first to keep reliable order.
            if (!_simulation.Enabled) Release(true);

            _inner.Poll(deltaTime);
            Release(false);
        }

        public void Dispose()
        {
            _inner.PlayerJoined -= OnPlayerJoined;
            _inner.PlayerLeft -= OnPlayerLeft;
            _inner.Disconnected -= OnDisconnected;
            _inner.MessageReceived -= OnInnerMessage;
            _pending.Clear();
            _inner.Dispose();
        }

        private void OnInnerMessage(int senderId, ArraySegment<byte> data, DeliveryMode delivery)
        {
            if (!_simulation.Enabled)
            {
                MessageReceived?.Invoke(senderId, data, delivery);
                return;
            }

            if (delivery == DeliveryMode.Unreliable && _random.NextDouble() * 100.0 < _simulation.PacketLossPercent) return;

            double jitter = _simulation.JitterMs > 0 ? (_random.NextDouble() * 2.0 - 1.0) * _simulation.JitterMs : 0.0;
            double releaseTime = _clock + Math.Max(0.0, _simulation.LatencyMs + jitter) / 1000.0;

            // Reliable messages stay in order, like a real reliable channel.
            if (delivery == DeliveryMode.Reliable)
            {
                releaseTime = Math.Max(releaseTime, _lastReliableRelease);
                _lastReliableRelease = releaseTime;
            }

            var copy = new byte[data.Count];
            if (data.Count > 0) Buffer.BlockCopy(data.Array, data.Offset, copy, 0, data.Count);
            _pending.Add(new Pending(releaseTime, _sequence++, senderId, copy, delivery));
        }

        private void Release(bool all)
        {
            if (_pending.Count == 0) return;

            _due.Clear();
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (!all && _pending[i].ReleaseTime > _clock) continue;
                _due.Add(_pending[i]);
                _pending.RemoveAt(i);
            }

            _due.Sort((a, b) =>
            {
                int byTime = a.ReleaseTime.CompareTo(b.ReleaseTime);
                return byTime != 0 ? byTime : a.Sequence.CompareTo(b.Sequence);
            });

            foreach (var message in _due)
                MessageReceived?.Invoke(message.SenderId, new ArraySegment<byte>(message.Data), message.Delivery);
        }

        private void OnPlayerJoined(int playerId) => PlayerJoined?.Invoke(playerId);
        private void OnPlayerLeft(int playerId) => PlayerLeft?.Invoke(playerId);

        private void OnDisconnected(DisconnectReason reason, string detail)
        {
            _pending.Clear();
            Disconnected?.Invoke(reason, detail);
        }
    }
}
