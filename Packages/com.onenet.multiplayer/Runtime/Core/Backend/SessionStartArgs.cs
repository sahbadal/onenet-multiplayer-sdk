using System;
using System.Collections.Generic;

namespace OneNet
{
    public sealed class SessionStartArgs
    {
        public string SessionName { get; set; }
        public SessionJoinMode JoinMode { get; set; } = SessionJoinMode.JoinOrCreate;
        public NetworkTopology Topology { get; set; } = NetworkTopology.Shared;
        public int MaxPlayers { get; set; } = 8;
        public string Region { get; set; } = SessionOptions.AutoRegion;
        public bool IsVisible { get; set; } = true;
        public bool IsOpen { get; set; } = true;
        public Dictionary<string, string> Properties { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public static SessionStartArgs FromSettings(SessionOptions options, string sessionName, SessionJoinMode joinMode)
        {
            return new SessionStartArgs
            {
                SessionName = sessionName,
                JoinMode = joinMode,
                Topology = options.Topology,
                MaxPlayers = options.MaxPlayers,
                Region = options.Region
            };
        }
    }
}
