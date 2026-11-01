using UnityEngine;

namespace OneNet
{
    // Runtime copy of the simulation settings. Changing it never touches the settings asset.
    public sealed class NetworkSimulation
    {
        private readonly DiagnosticsOptions _defaults;
        private int _latencyMs;
        private int _jitterMs;
        private float _packetLossPercent;

        internal NetworkSimulation(DiagnosticsOptions defaults)
        {
            _defaults = defaults;
            ResetToSettings();
        }

        public bool Enabled { get; set; }

        public int LatencyMs
        {
            get => _latencyMs;
            set => _latencyMs = Mathf.Clamp(value, 0, 1000);
        }

        public int JitterMs
        {
            get => _jitterMs;
            set => _jitterMs = Mathf.Clamp(value, 0, 500);
        }

        public float PacketLossPercent
        {
            get => _packetLossPercent;
            set => _packetLossPercent = Mathf.Clamp(value, 0f, 100f);
        }

        public void ResetToSettings()
        {
            Enabled = _defaults.Simulate;
            LatencyMs = _defaults.LatencyMs;
            JitterMs = _defaults.JitterMs;
            PacketLossPercent = _defaults.PacketLossPercent;
        }
    }
}
