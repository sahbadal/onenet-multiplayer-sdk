using System;
using UnityEngine;

namespace OneNet
{
    internal static class NetSerializer<T>
    {
        public static readonly bool IsSupported;
        public static readonly Action<NetWriter, T> Write;
        public static readonly Func<NetReader, T> Read;

        static NetSerializer()
        {
            var type = typeof(T);
            Action<NetWriter, T> write = null;
            Func<NetReader, T> read = null;

            if (type == typeof(bool))
            {
                write = (w, v) => w.WriteBool((bool)(object)v);
                read = r => (T)(object)r.ReadBool();
            }
            else if (type == typeof(byte))
            {
                write = (w, v) => w.WriteByte((byte)(object)v);
                read = r => (T)(object)r.ReadByte();
            }
            else if (type == typeof(int))
            {
                write = (w, v) => w.WriteInt((int)(object)v);
                read = r => (T)(object)r.ReadInt();
            }
            else if (type == typeof(uint))
            {
                write = (w, v) => w.WriteUInt((uint)(object)v);
                read = r => (T)(object)r.ReadUInt();
            }
            else if (type == typeof(long))
            {
                write = (w, v) => w.WriteLong((long)(object)v);
                read = r => (T)(object)r.ReadLong();
            }
            else if (type == typeof(float))
            {
                write = (w, v) => w.WriteFloat((float)(object)v);
                read = r => (T)(object)r.ReadFloat();
            }
            else if (type == typeof(double))
            {
                write = (w, v) => w.WriteDouble((double)(object)v);
                read = r => (T)(object)r.ReadDouble();
            }
            else if (type == typeof(string))
            {
                write = (w, v) => w.WriteString((string)(object)v);
                read = r => (T)(object)r.ReadString();
            }
            else if (type == typeof(Vector2))
            {
                write = (w, v) => w.WriteVector2((Vector2)(object)v);
                read = r => (T)(object)r.ReadVector2();
            }
            else if (type == typeof(Vector3))
            {
                write = (w, v) => w.WriteVector3((Vector3)(object)v);
                read = r => (T)(object)r.ReadVector3();
            }
            else if (type == typeof(Quaternion))
            {
                write = (w, v) => w.WriteQuaternion((Quaternion)(object)v);
                read = r => (T)(object)r.ReadQuaternion();
            }
            else if (type == typeof(Color))
            {
                write = (w, v) =>
                {
                    var color = (Color)(object)v;
                    w.WriteFloat(color.r);
                    w.WriteFloat(color.g);
                    w.WriteFloat(color.b);
                    w.WriteFloat(color.a);
                };
                read = r => (T)(object)new Color(r.ReadFloat(), r.ReadFloat(), r.ReadFloat(), r.ReadFloat());
            }
            else if (type.IsEnum)
            {
                write = (w, v) => w.WriteLong(Convert.ToInt64(v));
                read = r => (T)Enum.ToObject(type, r.ReadLong());
            }
            else if (typeof(INetSerializable).IsAssignableFrom(type) &&
                     (type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null))
            {
                write = (w, v) =>
                {
                    w.WriteBool(v != null);
                    if (v != null) ((INetSerializable)v).Serialize(w);
                };
                read = r =>
                {
                    if (!r.ReadBool()) return default;
                    // Boxed so a struct is filled in place, then unboxed back to T.
                    object boxed = Activator.CreateInstance(type);
                    ((INetSerializable)boxed).Deserialize(r);
                    return (T)boxed;
                };
            }

            IsSupported = write != null;
            Write = write;
            Read = read;
        }
    }
}
