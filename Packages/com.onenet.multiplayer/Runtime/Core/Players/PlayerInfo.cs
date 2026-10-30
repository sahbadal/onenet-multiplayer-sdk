using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    public sealed class PlayerInfo
    {
        private readonly Dictionary<string, string> _properties;

        internal PlayerInfo(int id, bool isLocal, string nickname, Dictionary<string, string> properties)
        {
            Id = id;
            IsLocal = isLocal;
            Nickname = nickname;
            _properties = properties;
        }

        public int Id { get; }
        public bool IsLocal { get; }
        public string Nickname { get; internal set; }
        public IReadOnlyDictionary<string, string> Properties => _properties;
        public GameObject Avatar { get; internal set; }

        internal bool WantsAvatar { get; set; }
        internal Dictionary<string, string> MutableProperties => _properties;

        public string GetProperty(string key, string fallback = null) =>
            key != null && _properties.TryGetValue(key, out var value) ? value : fallback;

        public override string ToString() => IsLocal ? $"{Nickname} (#{Id}, local)" : $"{Nickname} (#{Id})";
    }
}
