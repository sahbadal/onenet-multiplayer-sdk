using System;
using UnityEngine;

namespace OneNet
{
    public sealed class VoiceConnectArgs
    {
        public string RoomName { get; set; }
        public int LocalPlayerId { get; set; }
        public string Region { get; set; } = SessionOptions.AutoRegion;
        public bool Spatial { get; set; }
        public float MaxDistance { get; set; } = 25f;

        // Returns the avatar of a player so spatial voice can play from it, or null.
        public Func<int, Transform> FindAvatar { get; set; }
    }
}
