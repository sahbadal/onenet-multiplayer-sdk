using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    internal sealed class DiagnosticsService : IDiagnostics, IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -400;
        public const int PingHistoryLength = 40;

        private const float PingHistoryInterval = 0.25f;
        private const float Smoothing = 0.2f;

        private enum MessageType : byte
        {
            Ping = 1,
            Pong = 2
        }

        private static readonly NetworkStats EmptyStats = new NetworkStats();

        private readonly Dictionary<int, float> _pings = new Dictionary<int, float>();
        private readonly List<float> _pingHistory = new List<float>(PingHistoryLength);

        private MessageRouter _router;
        private ISession _session;
        private IPlayers _players;
        private IObjects _objects;
        private INetworkBackend _backend;
        private DiagnosticsOptions _options;
        private DiagnosticsOverlay _overlay;
        private double _clock;
        private double _nextPing;
        private float _historyTimer;

        public int Order => ModuleOrder;
        public NetworkStats Stats => _router != null ? _router.Stats : EmptyStats;
        public NetworkSimulation Simulation { get; private set; }
        public bool IsSimulating => Simulation != null && Simulation.Enabled;
        public bool OverlayVisible { get; set; }
        public int ServerPing => _backend.Find<IServerRttProvider>()?.ServerRttMs ?? -1;

        public int AveragePing
        {
            get
            {
                if (_pings.Count == 0) return -1;
                float total = 0f;
                foreach (float ping in _pings.Values) total += ping;
                return Mathf.RoundToInt(total / _pings.Count);
            }
        }

        internal ISession Session => _session;
        internal IPlayers Players => _players;
        internal IObjects Objects => _objects;
        internal string BackendId => _backend?.Id;
        internal IReadOnlyList<float> PingHistory => _pingHistory;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Diagnostics;
            OverlayVisible = _options.OverlayVisibleOnStart;

            context.Services.TryGet(out _backend);
            context.Services.TryGet(out _players);
            context.Services.TryGet(out _objects);
            if (context.Services.TryGet(out NetworkSimulation simulation)) Simulation = simulation;

            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Diagnostics, OnMessage);

            if (context.Services.TryGet(out _session))
            {
                _session.PlayerLeft += OnPlayerLeft;
                _session.Left += OnLeft;
            }

            context.Services.Register<IDiagnostics>(this);

            if (_options.ShowOverlay && Application.isPlaying && DiagnosticsOptions.IsDevelopment)
                _overlay = DiagnosticsOverlay.Create(this, _options.OverlayKey);
        }

        public void Shutdown()
        {
            if (_overlay != null) _overlay.Release();
            _overlay = null;

            if (_session != null)
            {
                _session.PlayerLeft -= OnPlayerLeft;
                _session.Left -= OnLeft;
            }

            _session = null;
            _players = null;
            _objects = null;
            _router = null;
            _backend = null;
            Simulation = null;
            _pings.Clear();
            _pingHistory.Clear();
        }

        public void Tick(float deltaTime)
        {
            _clock += deltaTime;
            if (_router == null) return;

            _router.Stats.Update(deltaTime);
            if (!_router.IsConnected) return;

            _historyTimer += deltaTime;
            if (_historyTimer >= PingHistoryInterval)
            {
                _historyTimer = 0f;
                if (_pingHistory.Count == PingHistoryLength) _pingHistory.RemoveAt(0);
                _pingHistory.Add(AveragePing);
            }

            if (_clock < _nextPing) return;
            _nextPing = _clock + _options.PingInterval;

            var writer = _router.Begin(MessageChannel.Diagnostics);
            writer.WriteByte((byte)MessageType.Ping);
            writer.WriteDouble(_clock);
            _router.Send(writer, MessageTarget.Others, PlayerIds.None, DeliveryMode.Unreliable);
        }

        public int GetPing(int playerId) =>
            _pings.TryGetValue(playerId, out float ping) ? Mathf.RoundToInt(ping) : -1;

        internal string StatusLine()
        {
            if (_session == null || _session.State == SessionState.Idle) return "Not in a session";

            int ping = AveragePing;
            return $"{_session.State}  |  {_session.Players.Count} players  |  {(ping < 0 ? "-" : ping + " ms")}";
        }

        internal static string FormatBytes(double bytes)
        {
            if (bytes < 1024) return $"{bytes:0} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024:0.0} KB";
            return $"{bytes / (1024 * 1024):0.00} MB";
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            var type = (MessageType)reader.ReadByte();
            double sentAt = reader.ReadDouble();

            if (type == MessageType.Ping)
            {
                var writer = _router.Begin(MessageChannel.Diagnostics);
                writer.WriteByte((byte)MessageType.Pong);
                writer.WriteDouble(sentAt);
                _router.Send(writer, MessageTarget.Player, senderId, DeliveryMode.Unreliable);
                return;
            }

            if (type != MessageType.Pong) return;

            float roundTrip = (float)((_clock - sentAt) * 1000.0);
            if (roundTrip < 0f) return;

            _pings[senderId] = _pings.TryGetValue(senderId, out float previous)
                ? Mathf.Lerp(previous, roundTrip, Smoothing)
                : roundTrip;
        }

        private void OnPlayerLeft(int playerId) => _pings.Remove(playerId);

        private void OnLeft(DisconnectReason reason)
        {
            _pings.Clear();
            _pingHistory.Clear();
        }
    }
}
