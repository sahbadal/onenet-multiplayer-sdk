using UnityEngine;

namespace OneNet
{
    internal struct TransformSnapshot
    {
        public const byte HasPosition = 1;
        public const byte HasRotation = 2;
        public const byte HasScale = 4;
        public const byte IsTeleport = 8;

        public double Time;
        public byte Flags;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;

        public bool Has(byte flag) => (Flags & flag) != 0;

        public static TransformSnapshot Lerp(in TransformSnapshot a, in TransformSnapshot b, float t)
        {
            return new TransformSnapshot
            {
                Time = a.Time + (b.Time - a.Time) * t,
                Flags = (byte)(b.Flags & ~IsTeleport),
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t),
                Scale = Vector3.Lerp(a.Scale, b.Scale, t)
            };
        }
    }
}
