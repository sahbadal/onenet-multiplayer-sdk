using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using OneNet.Transport.Local;

namespace OneNet.Tests
{
    public class LocalBackendTests
    {
        private sealed class Probe
        {
            public readonly List<int> Joined = new List<int>();
            public readonly List<int> Left = new List<int>();
            public readonly List<(int sender, byte[] data, DeliveryMode mode)> Messages = new List<(int, byte[], DeliveryMode)>();
            public readonly List<DisconnectReason> Disconnects = new List<DisconnectReason>();

            public Probe(INetworkBackend backend)
            {
                backend.PlayerJoined += id => Joined.Add(id);
                backend.PlayerLeft += id => Left.Add(id);
                backend.Disconnected += (reason, _) => Disconnects.Add(reason);
                backend.MessageReceived += (sender, data, mode) => Messages.Add((sender, ToArray(data), mode));
            }

            private static byte[] ToArray(ArraySegment<byte> segment)
            {
                var bytes = new byte[segment.Count];
                Array.Copy(segment.Array, segment.Offset, bytes, 0, segment.Count);
                return bytes;
            }
        }

        private LocalHub _hub;
        private readonly List<LocalBackend> _backends = new List<LocalBackend>();

        [SetUp]
        public void SetUp() => _hub = new LocalHub();

        [TearDown]
        public void TearDown()
        {
            foreach (var backend in _backends) backend.Dispose();
            _backends.Clear();
        }

        private LocalBackend NewBackend()
        {
            var backend = new LocalBackend(_hub);
            _backends.Add(backend);
            return backend;
        }

        private static SessionStartArgs Args(string room, SessionJoinMode mode = SessionJoinMode.JoinOrCreate, int maxPlayers = 8) =>
            new SessionStartArgs { SessionName = room, JoinMode = mode, MaxPlayers = maxPlayers };

        private static Result Start(LocalBackend backend, SessionStartArgs args) =>
            backend.StartAsync(args, CancellationToken.None).Result;

        private void PollAll()
        {
            foreach (var backend in _backends) backend.Poll(0f);
        }

        private static ArraySegment<byte> Bytes(params byte[] values) => new ArraySegment<byte>(values);

        [Test]
        public void FirstPlayer_IsHost_AndSeesItself()
        {
            var a = NewBackend();
            var probe = new Probe(a);

            Assert.IsTrue(Start(a, Args("room")).IsSuccess);
            PollAll();

            Assert.IsTrue(a.IsConnected);
            Assert.IsTrue(a.IsHost);
            Assert.AreEqual(1, a.LocalPlayerId);
            CollectionAssert.AreEqual(new[] { 1 }, probe.Joined);
        }

        [Test]
        public void SecondPlayer_BothSeeEachOther()
        {
            var a = NewBackend();
            var b = NewBackend();
            var probeA = new Probe(a);
            var probeB = new Probe(b);

            Start(a, Args("room"));
            Start(b, Args("room"));
            PollAll();

            CollectionAssert.AreEquivalent(new[] { 1, 2 }, probeA.Joined);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, probeB.Joined);
            Assert.IsFalse(b.IsHost);
        }

        [Test]
        public void Join_MissingRoom_FailsRoomNotFound()
        {
            var result = Start(NewBackend(), Args("nope", SessionJoinMode.Join));
            Assert.AreEqual(OneNetErrors.Session.RoomNotFound, result.Error);
        }

        [Test]
        public void Create_ExistingRoom_FailsRoomExists()
        {
            Start(NewBackend(), Args("room"));
            var result = Start(NewBackend(), Args("room", SessionJoinMode.Create));

            Assert.AreEqual(OneNetErrors.Session.RoomExists, result.Error);
        }

        [Test]
        public void Join_FullRoom_FailsRoomFull()
        {
            Start(NewBackend(), Args("room", maxPlayers: 1));
            var result = Start(NewBackend(), Args("room"));

            Assert.AreEqual(OneNetErrors.Session.RoomFull, result.Error);
        }

        [Test]
        public void EmptyName_FailsInvalidName()
        {
            Assert.AreEqual(OneNetErrors.Session.InvalidName, Start(NewBackend(), Args("")).Error);
        }

        [Test]
        public void StartTwice_FailsAlreadyActive()
        {
            var a = NewBackend();
            Start(a, Args("room"));

            Assert.AreEqual(OneNetErrors.Session.AlreadyActive, Start(a, Args("other")).Error);
        }

        [Test]
        public void DedicatedServer_IsNotSupported()
        {
            var args = Args("room");
            args.Topology = NetworkTopology.DedicatedServer;

            Assert.AreEqual(OneNetErrors.Core.NotSupported, Start(NewBackend(), args).Error);
        }

        [Test]
        public void CancelledToken_FailsCancelled()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();

            var result = NewBackend().StartAsync(Args("room"), cts.Token).Result;

            Assert.AreEqual(OneNetErrors.Session.Cancelled, result.Error);
        }

        [Test]
        public void Send_RoutesByTarget()
        {
            var a = NewBackend();
            var b = NewBackend();
            var c = NewBackend();
            var pa = new Probe(a);
            var pb = new Probe(b);
            var pc = new Probe(c);
            Start(a, Args("room"));
            Start(b, Args("room"));
            Start(c, Args("room"));
            PollAll();

            b.Send(MessageTarget.All, PlayerIds.None, Bytes(1), DeliveryMode.Reliable);
            b.Send(MessageTarget.Others, PlayerIds.None, Bytes(2), DeliveryMode.Reliable);
            b.Send(MessageTarget.Host, PlayerIds.None, Bytes(3), DeliveryMode.Unreliable);
            b.Send(MessageTarget.Player, 3, Bytes(4), DeliveryMode.Reliable);
            PollAll();

            Assert.AreEqual(3, pa.Messages.Count);
            Assert.AreEqual(1, pb.Messages.Count);
            Assert.AreEqual(3, pc.Messages.Count);
            Assert.AreEqual(3, pa.Messages[2].data[0]);
            Assert.AreEqual(DeliveryMode.Unreliable, pa.Messages[2].mode);
            Assert.AreEqual(4, pc.Messages[2].data[0]);
            Assert.AreEqual(2, pa.Messages[0].sender);
        }

        [Test]
        public void Send_CopiesPayload()
        {
            var a = NewBackend();
            var probe = new Probe(a);
            Start(a, Args("room"));

            var buffer = new byte[] { 7 };
            a.Send(MessageTarget.All, PlayerIds.None, new ArraySegment<byte>(buffer), DeliveryMode.Reliable);
            buffer[0] = 99;
            PollAll();

            Assert.AreEqual(7, probe.Messages[0].data[0]);
        }

        [Test]
        public void HostLeaves_OthersSeeLeft_AndHostMigrates()
        {
            var a = NewBackend();
            var b = NewBackend();
            var probeB = new Probe(b);
            Start(a, Args("room"));
            Start(b, Args("room"));
            PollAll();

            a.StopAsync().Wait();
            PollAll();

            CollectionAssert.AreEqual(new[] { 1 }, probeB.Left);
            Assert.IsTrue(b.IsHost);
        }

        [Test]
        public void Stop_RaisesRequested_AndLastLeaveRemovesRoom()
        {
            var a = NewBackend();
            var probe = new Probe(a);
            Start(a, Args("room"));

            a.StopAsync().Wait();

            CollectionAssert.AreEqual(new[] { DisconnectReason.Requested }, probe.Disconnects);
            Assert.IsFalse(a.IsConnected);
            Assert.AreEqual(0, _hub.RoomCount);
        }

        [Test]
        public void SimulateDisconnect_RaisesReason()
        {
            var a = NewBackend();
            var probe = new Probe(a);
            Start(a, Args("room"));

            a.SimulateDisconnect(DisconnectReason.Timeout);

            CollectionAssert.AreEqual(new[] { DisconnectReason.Timeout }, probe.Disconnects);
        }

        [Test]
        public void Factory_IsAutoDiscovered()
        {
            BackendRegistry.Rediscover();

            Assert.IsTrue(BackendRegistry.TryGet(LocalTransportInfo.Id, out var factory));
            Assert.IsInstanceOf<LocalBackendFactory>(factory);
        }
    }
}
