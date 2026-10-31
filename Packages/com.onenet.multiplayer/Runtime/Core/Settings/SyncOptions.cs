using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class SyncOptions
    {
        public const int MaxSendRate = 60;

        [Tooltip("Transform updates per second sent by the owner.")]
        [Range(1, MaxSendRate)]
        [SerializeField] internal int sendRate = 20;

        [Tooltip("How far behind remote objects are shown, in seconds. Higher is smoother, lower is more responsive.")]
        [Range(0f, 1f)]
        [SerializeField] internal float interpolationDelay = 0.1f;

        [Tooltip("Full state is resent at this interval even when nothing changed, for late joiners and lost packets.")]
        [Range(0.1f, 10f)]
        [SerializeField] internal float keyframeInterval = 1f;

        [Min(0f)]
        [SerializeField] internal float positionThreshold = 0.001f;

        [Tooltip("Degrees.")]
        [Min(0f)]
        [SerializeField] internal float rotationThreshold = 0.1f;

        public int SendRate => sendRate;
        public float InterpolationDelay => interpolationDelay;
        public float KeyframeInterval => keyframeInterval;
        public float PositionThreshold => positionThreshold;
        public float RotationThreshold => rotationThreshold;

        internal void Sanitize()
        {
            sendRate = Mathf.Clamp(sendRate, 1, MaxSendRate);
            interpolationDelay = Mathf.Clamp(interpolationDelay, 0f, 1f);
            keyframeInterval = Mathf.Clamp(keyframeInterval, 0.1f, 10f);
            positionThreshold = Mathf.Max(0f, positionThreshold);
            rotationThreshold = Mathf.Max(0f, rotationThreshold);
        }
    }
}
