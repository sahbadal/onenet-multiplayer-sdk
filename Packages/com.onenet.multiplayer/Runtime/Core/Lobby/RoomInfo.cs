using System;
using System.Collections.Generic;

namespace OneNet
{
    public sealed class RoomInfo
    {
        private static readonly IReadOnlyDictionary<string, string> NoProperties =
            new Dictionary<string, string>(0, StringComparer.Ordinal);

        public RoomInfo(string name, int playerCount, int maxPlayers, bool isOpen,
            IReadOnlyDictionary<string, string> properties)
        {
            Name = name;
            PlayerCount = playerCount;
            MaxPlayers = maxPlayers;
            IsOpen = isOpen;
            Properties = properties == null || properties.Count == 0
                ? NoProperties
                : new Dictionary<string, string>(ToDictionary(properties), StringComparer.Ordinal);
        }

        public string Name { get; }
        public int PlayerCount { get; }
        public int MaxPlayers { get; }
        public bool IsOpen { get; }
        public IReadOnlyDictionary<string, string> Properties { get; }

        public bool IsFull => MaxPlayers > 0 && PlayerCount >= MaxPlayers;

        public string GetProperty(string key, string fallback = null) =>
            key != null && Properties.TryGetValue(key, out var value) ? value : fallback;

        public override string ToString() => $"{Name} ({PlayerCount}/{MaxPlayers})";

        private static Dictionary<string, string> ToDictionary(IReadOnlyDictionary<string, string> source)
        {
            var result = new Dictionary<string, string>(source.Count, StringComparer.Ordinal);
            foreach (var pair in source) result[pair.Key] = pair.Value;
            return result;
        }
    }
}
