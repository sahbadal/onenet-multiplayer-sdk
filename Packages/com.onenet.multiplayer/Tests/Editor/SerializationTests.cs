using System;
using NUnit.Framework;
using UnityEngine;

namespace OneNet.Tests
{
    public class SerializationTests
    {
        [Test]
        public void AllTypes_RoundTrip()
        {
            var w = new NetWriter();
            w.WriteByte(200);
            w.WriteBool(true);
            w.WriteInt(-123456);
            w.WriteUInt(uint.MaxValue);
            w.WriteLong(long.MinValue);
            w.WriteULong(ulong.MaxValue);
            w.WriteFloat(3.25f);
            w.WriteDouble(-1.5e100);
            w.WriteString("hello");
            w.WriteString(null);
            w.WriteString("");
            w.WriteString("नमस्ते 👋");
            w.WriteBytes(new byte[] { 1, 2, 3 });
            w.WriteVector2(new Vector2(1, 2));
            w.WriteVector3(new Vector3(1, 2, 3));
            w.WriteQuaternion(new Quaternion(0.1f, 0.2f, 0.3f, 0.4f));

            var r = new NetReader(w.ToSegment());
            Assert.AreEqual(200, r.ReadByte());
            Assert.IsTrue(r.ReadBool());
            Assert.AreEqual(-123456, r.ReadInt());
            Assert.AreEqual(uint.MaxValue, r.ReadUInt());
            Assert.AreEqual(long.MinValue, r.ReadLong());
            Assert.AreEqual(ulong.MaxValue, r.ReadULong());
            Assert.AreEqual(3.25f, r.ReadFloat());
            Assert.AreEqual(-1.5e100, r.ReadDouble());
            Assert.AreEqual("hello", r.ReadString());
            Assert.IsNull(r.ReadString());
            Assert.AreEqual("", r.ReadString());
            Assert.AreEqual("नमस्ते 👋", r.ReadString());
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, r.ReadBytes());
            Assert.AreEqual(new Vector2(1, 2), r.ReadVector2());
            Assert.AreEqual(new Vector3(1, 2, 3), r.ReadVector3());
            Assert.AreEqual(new Quaternion(0.1f, 0.2f, 0.3f, 0.4f), r.ReadQuaternion());
            Assert.AreEqual(0, r.Remaining);
        }

        [Test]
        public void SmallInts_TakeOneByte()
        {
            foreach (int value in new[] { 0, 1, -1, 63, -64 })
            {
                var w = new NetWriter();
                w.WriteInt(value);
                Assert.AreEqual(1, w.Length, $"{value} should be 1 byte");
            }
        }

        [Test]
        public void ReadPastEnd_Throws()
        {
            var r = new NetReader(new ArraySegment<byte>(new byte[] { 1, 2 }));
            Assert.Throws<NetReadException>(() => r.ReadFloat());
        }

        [Test]
        public void Writer_GrowsBeyondCapacity()
        {
            var w = new NetWriter(16);
            string big = new string('x', 1000);
            w.WriteString(big);

            Assert.AreEqual(big, new NetReader(w.ToSegment()).ReadString());
        }

        [Test]
        public void Reset_ReusesWriter()
        {
            var w = new NetWriter();
            w.WriteInt(5);
            w.Reset();
            w.WriteInt(7);

            Assert.AreEqual(1, w.Length);
            Assert.AreEqual(7, new NetReader(w.ToSegment()).ReadInt());
        }

        [Test]
        public void Reader_RespectsSegmentOffset()
        {
            var r = new NetReader(new ArraySegment<byte>(new byte[] { 9, 9, 42, 9 }, 2, 1));

            Assert.AreEqual(42, r.ReadByte());
            Assert.AreEqual(0, r.Remaining);
        }

        [Test]
        public void InvalidUtf8_Throws()
        {
            var bytes = new byte[] { 3, 0xFF, 0xFE };
            Assert.Throws<NetReadException>(() => new NetReader(new ArraySegment<byte>(bytes)).ReadString());
        }
    }
}
