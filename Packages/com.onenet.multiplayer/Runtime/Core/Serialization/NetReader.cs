using System;
using System.Text;
using UnityEngine;

namespace OneNet
{
    public sealed class NetReader
    {
        private const int MaxStringBytes = 1 << 20;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        private byte[] _buffer = Array.Empty<byte>();
        private int _end;

        public NetReader()
        {
        }

        public NetReader(ArraySegment<byte> data) => Reset(data);

        public int Position { get; private set; }
        public int Remaining => _end - Position;

        public void Reset(ArraySegment<byte> data)
        {
            _buffer = data.Array ?? Array.Empty<byte>();
            Position = data.Array == null ? 0 : data.Offset;
            _end = Position + data.Count;
        }

        public byte ReadByte()
        {
            Require(1);
            return _buffer[Position++];
        }

        public bool ReadBool() => ReadByte() != 0;

        public uint ReadUInt()
        {
            uint result = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = ReadByte();
                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
            }
            throw new NetReadException("Malformed varint.");
        }

        public int ReadInt()
        {
            uint value = ReadUInt();
            return (int)(value >> 1) ^ -(int)(value & 1);
        }

        public ulong ReadULong()
        {
            ulong result = 0;
            for (int shift = 0; shift < 70; shift += 7)
            {
                byte b = ReadByte();
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
            }
            throw new NetReadException("Malformed varint.");
        }

        public long ReadLong()
        {
            ulong value = ReadULong();
            return (long)(value >> 1) ^ -(long)(value & 1);
        }

        public float ReadFloat() => BitConverter.Int32BitsToSingle((int)ReadFixed32());

        public double ReadDouble() => BitConverter.Int64BitsToDouble((long)ReadFixed64());

        public string ReadString()
        {
            uint header = ReadUInt();
            if (header == 0) return null;

            uint length = header - 1;
            if (length > MaxStringBytes) throw new NetReadException($"String too long ({length} bytes).");
            Require((int)length);

            try
            {
                string value = Utf8.GetString(_buffer, Position, (int)length);
                Position += (int)length;
                return value;
            }
            catch (ArgumentException e)
            {
                throw new NetReadException("Invalid UTF-8 string.", e);
            }
        }

        public byte[] ReadBytes()
        {
            uint count = ReadUInt();
            if (count > Remaining) throw new NetReadException($"Byte array of {count} exceeds remaining {Remaining}.");

            var result = new byte[count];
            Buffer.BlockCopy(_buffer, Position, result, 0, (int)count);
            Position += (int)count;
            return result;
        }

        public ArraySegment<byte> ReadRemaining()
        {
            var segment = new ArraySegment<byte>(_buffer, Position, Remaining);
            Position = _end;
            return segment;
        }

        public Vector2 ReadVector2() => new Vector2(ReadFloat(), ReadFloat());

        public Vector3 ReadVector3() => new Vector3(ReadFloat(), ReadFloat(), ReadFloat());

        public Quaternion ReadQuaternion() => new Quaternion(ReadFloat(), ReadFloat(), ReadFloat(), ReadFloat());

        private uint ReadFixed32()
        {
            Require(4);
            uint value = (uint)(_buffer[Position]
                                | _buffer[Position + 1] << 8
                                | _buffer[Position + 2] << 16
                                | _buffer[Position + 3] << 24);
            Position += 4;
            return value;
        }

        private ulong ReadFixed64()
        {
            ulong low = ReadFixed32();
            ulong high = ReadFixed32();
            return low | (high << 32);
        }

        private void Require(int count)
        {
            if (count < 0 || Remaining < count)
                throw new NetReadException($"Tried to read {count} bytes, only {Remaining} left.");
        }
    }
}
