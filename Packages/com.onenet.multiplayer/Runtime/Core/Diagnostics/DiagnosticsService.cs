using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OneNet
{
    internal sealed class DiagnosticsService : IDiagnostics, IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -400;
        private const float Smoothing = 0.2f;

        private enum MessageType : byte
        {
            Ping = 1,
            Pong = 2
        }

        private static readonly NetworkStats EmptyStats = new NetworkStats();

        private readonly Dictionary<int, float> _pings = new Dictionary<int, float>();

        private MessageRouter _router;
        private ISession _session;
        private INetworkBackend _backend;
        private DiagnosticsOptions _options;
        private DiagnosticsOverlay _overlay;
        private double _clock;
        private double _nextPing;

        public int Order => ModuleOrder;
        public NetworkStats Stats => _router != null ? _router.Stats : EmptyStats;
        public bool IsSimulating => _backend.Find<SimulatedBackend>() != null;
        public bool OverlayVisible { get; set; }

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

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Diagnostics;
            OverlayVisible = _options.OverlayVisibleOnStart;

            context.Services.TryGet(out _backend);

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
            _router = null;
            _backend = null;
            _pings.Clear();
        }

        public void Tick(float deltaTime)
        {
            _clock += deltaTime;
            if (_router == null) return;

            _router.Stats.Update(deltaTime);

            if (!_router.IsConnected || _clock < _nextPing) return;
            _nextPing = _clock + _options.PingInterval;

            var writer = _router.Begin(MessageChannel.Diagnostics);
            writer.WriteByte((byte)MessageType.Ping);
            writer.WriteDouble(_clock);
            _router.Send(writer, MessageTarget.Others, PlayerIds.None, DeliveryMode.Unreliable);
        }

        public int GetPing(int playerId) =>
            _pings.TryGetValue(playerId, out float ping) ? Mathf.RoundToInt(ping) : -1;

        internal string BuildReport()
        {
            var text = new StringBuilder();
            text.AppendLine($"<b>OneNet {OneNetInfo.Version}</b>   {(_backend != null ? _backend.Id : "no backend")}");

            if (_session != null)
            {
                string room = _session.Name != null ? $" '{_session.Name}'" : string.Empty;
                string host = _session.IsHost ? "  (host)" : string.Empty;
                text.AppendLine($"Session: {_session.State}{room}  Players: {_session.Players.Count}{host}");

                int average = AveragePing;
                text.AppendLine($"Ping: {(average < 0 ? "-" : average + " ms")}");
                foreach (int playerId in _session.Players)
                {
                    if (playerId == _session.LocalPlayerId) continue;
                    int ping = GetPing(playerId);
                    text.AppendLine($"   Player {playerId}: {(ping < 0 ? "-" : ping + " ms")}");
                }
            }

            var stats = Stats;
            text.AppendLine($"In:  {FormatBytes(stats.BytesReceivedPerSecond)}/s   {stats.MessagesReceivedPerSecond:0} msg/s");
            text.AppendLine($"Out: {FormatBytes(stats.BytesSentPerSecond)}/s   {stats.MessagesSentPerSecond:0} msg/s");
            text.AppendLine($"Total: in {FormatBytes(stats.BytesReceived)}, out {FormatBytes(stats.BytesSent)}");

            if (IsSimulating)
            {
                text.AppendLine($"<color=#ffcc33>Simulating {_options.LatencyMs} ms ±{_options.JitterMs}, " +
                                $"{_options.PacketLossPercent:0.#}% loss</color>");
            }

            text.Append($"<color=#999999>{_options.OverlayKey} to hide</color>");
            return text.ToString();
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

        private void OnLeft(DisconnectReason reason) => _pings.Clear();

        private static string FormatBytes(double bytes)
        {
            if (bytes < 1024) return $"{bytes:0} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024:0.0} KB";
            return $"{bytes / (1024 * 1024):0.00} MB";
        }
    }
}
