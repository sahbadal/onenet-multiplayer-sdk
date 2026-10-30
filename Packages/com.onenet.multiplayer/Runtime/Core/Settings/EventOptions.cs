using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class EventOptions
    {
        public const int MinPayloadBytes = 64;
        public const int MaxPayloadBytesLimit = 64 * 1024;
        public const int MaxEventsPerSecondLimit = 1000;

        [Range(MinPayloadBytes, MaxPayloadBytesLimit)]
        [SerializeField] internal int maxPayloadBytes = 1024;

        [Tooltip("Per sender. Extra events are dropped with ON-RPC-004.")]
        [Range(1, MaxEventsPerSecondLimit)]
        [SerializeField] internal int maxEventsPerSecond = 30;

        public int MaxPayloadBytes => maxPayloadBytes;
        public int MaxEventsPerSecond => maxEventsPerSecond;

        internal void Sanitize()
        {
            maxPayloadBytes = Mathf.Clamp(maxPayloadBytes, MinPayloadBytes, MaxPayloadBytesLimit);
            maxEventsPerSecond = Mathf.Clamp(maxEventsPerSecond, 1, MaxEventsPerSecondLimit);
        }
    }
}
