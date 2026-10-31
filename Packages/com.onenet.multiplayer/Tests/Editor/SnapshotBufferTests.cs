using NUnit.Framework;
using UnityEngine;

namespace OneNet.Tests
{
    public class SnapshotBufferTests
    {
        private static TransformSnapshot At(double time, float x, byte extraFlags = 0) => new TransformSnapshot
        {
            Time = time,
            Flags = (byte)(TransformSnapshot.HasPosition | extraFlags),
            Position = new Vector3(x, 0f, 0f)
        };

        [Test]
        public void Empty_ReturnsFalse()
        {
            Assert.IsFalse(new SnapshotBuffer().TrySample(0f, 0.1, 5f, out _));
        }

        [Test]
        public void InterpolatesBetweenSnapshots()
        {
            var buffer = new SnapshotBuffer();
            buffer.Add(At(0, 0f));
            buffer.Add(At(1, 10f));

            Assert.IsTrue(buffer.TrySample(0f, 0.5, 100f, out var pose));
            Assert.AreEqual(5f, pose.Position.x, 0.001f);
        }

        [Test]
        public void HoldsLatest_WhenPlaybackPassesIt()
        {
            var buffer = new SnapshotBuffer();
            buffer.Add(At(0, 0f));
            buffer.Add(At(1, 10f));

            buffer.TrySample(0f, 0, 100f, out _);
            buffer.TrySample(0.3f, 0, 100f, out var pose);

            Assert.AreEqual(10f, pose.Position.x, 0.001f);
        }

        [Test]
        public void OutOfOrderSnapshot_IsIgnored()
        {
            var buffer = new SnapshotBuffer();
            buffer.Add(At(1, 0f));
            buffer.Add(At(0.5, 5f));

            Assert.AreEqual(1, buffer.Count);
        }

        [Test]
        public void Teleport_ClearsHistory()
        {
            var buffer = new SnapshotBuffer();
            buffer.Add(At(0, 0f));
            buffer.Add(At(1, 100f, TransformSnapshot.IsTeleport));

            Assert.AreEqual(1, buffer.Count);
            buffer.TrySample(0f, 0.5, 1000f, out var pose);
            Assert.AreEqual(100f, pose.Position.x, 0.001f);
        }

        [Test]
        public void BigJump_SnapsInsteadOfSliding()
        {
            var buffer = new SnapshotBuffer();
            buffer.Add(At(0, 0f));
            buffer.Add(At(1, 50f));

            buffer.TrySample(0f, 0.5, 5f, out var pose);

            Assert.AreEqual(50f, pose.Position.x, 0.001f);
        }
    }
}
