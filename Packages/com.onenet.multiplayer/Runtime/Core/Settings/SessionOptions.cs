using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class SessionOptions
    {
        public const int MaxPlayersLimit = 128;
        public const int MaxReconnectAttempts = 10;
        public const string AutoRegion = "auto";

        [Tooltip("Shared: each client owns its objects. HostClient: one player hosts. DedicatedServer: headless server.")]
        [SerializeField] internal NetworkTopology topology = NetworkTopology.Shared;

        [Range(1, MaxPlayersLimit)]
        [SerializeField] internal int maxPlayers = 8;

        [Tooltip("Backend region code, or \"auto\" for best ping.")]
        [SerializeField] internal string region = AutoRegion;

        [Min(1f)]
        [SerializeField] internal float connectTimeoutSeconds = 15f;

        [SerializeField] internal bool autoReconnect = true;

        [Range(0, MaxReconnectAttempts)]
        [SerializeField] internal int reconnectAttempts = 3;

        public NetworkTopology Topology => topology;
        public int MaxPlayers => maxPlayers;
        public string Region => region;
        public float ConnectTimeoutSeconds => connectTimeoutSeconds;
        public bool AutoReconnect => autoReconnect;
        public int ReconnectAttempts => reconnectAttempts;

        internal void Sanitize()
        {
            maxPlayers = Mathf.Clamp(maxPlayers, 1, MaxPlayersLimit);
            if (string.IsNullOrWhiteSpace(region)) region = AutoRegion;
            connectTimeoutSeconds = Mathf.Max(1f, connectTimeoutSeconds);
            reconnectAttempts = Mathf.Clamp(reconnectAttempts, 0, MaxReconnectAttempts);
        }
    }
}
