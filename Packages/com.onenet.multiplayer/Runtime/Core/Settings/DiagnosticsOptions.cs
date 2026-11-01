using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class DiagnosticsOptions
    {
        [Tooltip("Show the stats overlay. Only in the editor and development builds.")]
        [SerializeField] internal bool showOverlay = true;

        [Tooltip("Key that shows or hides the overlay.")]
        [SerializeField] internal KeyCode overlayKey = KeyCode.F3;

        [SerializeField] internal bool overlayVisibleOnStart;

        [Tooltip("Seconds between ping measurements.")]
        [Range(0.2f, 10f)]
        [SerializeField] internal float pingInterval = 1f;

        [Header("Network Simulation (editor and development builds only)")]
        [SerializeField] internal bool simulate;

        [Tooltip("Extra delay added to every received message, in milliseconds.")]
        [Range(0, 1000)]
        [SerializeField] internal int latencyMs = 100;

        [Tooltip("Random variation added to the latency, in milliseconds.")]
        [Range(0, 500)]
        [SerializeField] internal int jitterMs = 20;

        [Tooltip("Percent of unreliable messages that are dropped. Reliable messages are never dropped.")]
        [Range(0f, 100f)]
        [SerializeField] internal float packetLossPercent;

        public static bool IsDevelopment => Application.isEditor || Debug.isDebugBuild;

        public bool ShowOverlay => showOverlay;
        public KeyCode OverlayKey => overlayKey;
        public bool OverlayVisibleOnStart => overlayVisibleOnStart;
        public float PingInterval => pingInterval;
        public bool Simulate => simulate;
        public int LatencyMs => latencyMs;
        public int JitterMs => jitterMs;
        public float PacketLossPercent => packetLossPercent;

        internal void Sanitize()
        {
            pingInterval = Mathf.Clamp(pingInterval, 0.2f, 10f);
            latencyMs = Mathf.Clamp(latencyMs, 0, 1000);
            jitterMs = Mathf.Clamp(jitterMs, 0, 500);
            packetLossPercent = Mathf.Clamp(packetLossPercent, 0f, 100f);
        }
    }
}
