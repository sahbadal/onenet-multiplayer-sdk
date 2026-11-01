using System;
using System.Collections.Generic;

namespace OneNet
{
    public sealed class RoomOptions
    {
        public string Name { get; set; }
        public bool IsVisible { get; set; } = true;

        // 0 uses Max Players from the session settings.
        public int MaxPlayers { get; set; }

        public Dictionary<string, string> Properties { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }
}
