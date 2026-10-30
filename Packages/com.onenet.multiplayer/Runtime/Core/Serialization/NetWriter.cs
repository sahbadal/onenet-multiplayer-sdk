using System;
using System.Text;
using UnityEngine;

namespace OneNet
{
    public sealed class NetWriter
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private byte[] _buffer;

        public NetWriter(int capacity = 256)
        {
            _buffer = new byte[Math.Max(16, capacity)];
        }

        public int Length { get; private set; }

        public void Reset() => Length = 0;

        public ArraySegment<byte> ToSegment() => new ArraySegment<byte>(_buffer, 0, Length);

        public byte[] ToArray()
        {
            var result = new byte[Length];
            Buffer.BlockCopy(_buffer, 0, result, 0, Length);
            return result;
        }

        public void WriteByte(byte value)
        {
            Ensure(1);
            _buffer[Length++] = value;
        }

        public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

        public void WriteUInt(uint value)
        {
            Ensure(5);
            while (value >= 0x80)
            {
                _buffer[Length++] = (byte)(value | 0x80);
                value >>= 7;
            }
            _buffer[Length++] = (byte)value;
        }

        // Zigzag keeps small negative numbers small on the wire.
        public void WriteInt(int value) => WriteUInt((uint)((value << 1) ^ (value >> 31)));

        public void WriteULong(ulong value)
        {
            Ensure(10);
            while (value >= 0x80)
            {
                _buffer[Length++] = (byte)(value | 0x80);
                value >>= 7;
            }
            _buffer[Length++] = (byte)value;
        }

        public void WriteLong(long value) => WriteULong((ulong)((value << 1) ^ (value >> 63)));

        public void WriteFloat(float value) => WriteFixed32((uint)BitConverter.SingleToInt32Bits(value));

        public void WriteDouble(double value) => WriteFixed64((ulong)BitConverter.DoubleToInt64Bits(value));

        public void WriteString(string value)
        {
            if (value == null)
            {
                WriteUInt(0);
                return;
            }

            int byteCount = Utf8.GetByteCount(value);
            WriteUInt((uint)byteCount + 1);
            Ensure(byteCount);
            Utf8.GetBytes(value, 0, value.Length, _buffer, Length);
            Length += byteCount;
        }

        public void WriteBytes(byte[] value) =>
            WriteBytes(value == null ? default : new ArraySegment<byte>(value));

        public void WriteBytes(ArraySegment<byte> value)
        {
            WriteUInt((uint)value.Count);
            WriteRaw(value);
        }

        public void WriteRaw(ArraySegment<byte> value)
        {
            if (value.Count == 0) return;
            Ensure(value.Count);
            Buffer.BlockCopy(value.Array, value.Offset, _buffer, Length, value.Count);
            Length += value.Count;
        }

        public void WriteVector2(Vector2 value)
        {
            WriteFloat(value.x);
            WriteFloat(value.y);
        }

        public void WriteVector3(Vector3 value)
        {
            WriteFloat(value.x);
            WriteFloat(value.y);
            WriteFloat(value.z);
        }

        public void WriteQuaternion(Quaternion value)
        {
            WriteFloat(value.x);
            WriteFloat(value.y);
            WriteFloat(value.z);
            WriteFloat(value.w);
        }

        private void WriteFixed32(uint value)
        {
            Ensure(4);
            _buffer[Length++] = (byte)value;
            _buffer[Length++] = (byte)(value >> 8);
            _buffer[Length++] = (byte)(value >> 16);
            _buffer[Length++] = (byte)(value >> 24);
        }

        private void WriteFixed64(ulong value)
        {
            WriteFixed32((uint)value);
            WriteFixed32((uint)(value >> 32));
        }

        private void Ensure(int extra)
        {
            int needed = Length + extra;
            if (needed <= _buffer.Length) return;

            int size = _buffer.Length * 2;
            while (size < needed) size *= 2;
            Array.Resize(ref _buffer, size);
        }
    }
}
