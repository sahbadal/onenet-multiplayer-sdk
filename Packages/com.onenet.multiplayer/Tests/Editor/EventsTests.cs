using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;

namespace OneNet.Tests
{
    public class EventsTests
    {
        private struct Move : INetSerializable
        {
            public Vector3 Position;
            public int Speed;

            public void Serialize(NetWriter writer)
            {
                writer.WriteVector3(Position);
                writer.WriteInt(Speed);
            }

            public void Deserialize(NetReader reader)
            {
                Position = reader.ReadVector3();
                Speed = reader.ReadInt();
            }
        }

        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly MessageRouter Router = new MessageRouter();
            public readonly EventsService Events = new EventsService();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Events.Initialize(context);
            }

            public void Join(string room = "room")
            {
                var result = Backend.StartAsync(new SessionStartArgs { SessionName = room }, CancellationToken.None).Result;
                Assert.IsTrue(result.IsSuccess, result.ToString());
            }

            public void Dispose()
            {
                Events.Shutdown();
                Router.Shutdown();
                Backend.Dispose();
            }
        }

        private LocalHub _hub;
        private OneNetSettings _settings;
        private readonly List<Client> _clients = new List<Client>();

        [SetUp]
        public void SetUp()
        {
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            OneNetLog.SetSink(new NullSink());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients) client.Dispose();
            _clients.Clear();
            UnityEngine.Object.DestroyImmediate(_settings);
            OneNetLog.ResetToDefaults();
        }

        private Client NewClient(bool join = true)
        {
            var client = new Client(_hub, _settings);
            _clients.Add(client);
            if (join) client.Join();
            return client;
        }

        private void PollAll()
        {
            foreach (var client in _clients) client.Backend.Poll(0f);
        }

        [Test]
        public void SendAll_ReachesEveryone_IncludingSender()
        {
            var a = NewClient();
            var b = NewClient();
            PollAll();

            var aSenders = new List<int>();
            var bSenders = new List<int>();
            a.Events.On("wave", m => aSenders.Add(m.SenderId));
            b.Events.On("wave", m => bSenders.Add(m.SenderId));

            Assert.IsTrue(a.Events.Send("wave").IsSuccess);
            PollAll();

            CollectionAssert.AreEqual(new[] { 1 }, aSenders);
            CollectionAssert.AreEqual(new[] { 1 }, bSenders);
        }

        [Test]
        public void Targets_RouteCorrectly()
        {
            var a = NewClient();
            var b = NewClient();
            var c = NewClient();
            PollAll();

            var received = new Dictionary<string, List<int>>
            {
                ["a"] = new List<int>(), ["b"] = new List<int>(), ["c"] = new List<int>()
            };
            a.Events.On("x", m => received["a"].Add(m.Payload.Count));
            b.Events.On("x", m => received["b"].Add(m.Payload.Count));
            c.Events.On("x", m => received["c"].Add(m.Payload.Count));

            b.Events.Send("x", EventTarget.Others);
            b.Events.Send("x", EventTarget.Host);
            b.Events.Send("x", EventTarget.Player(3));
            PollAll();

            Assert.AreEqual(2, received["a"].Count);
            Assert.AreEqual(0, received["b"].Count);
            Assert.AreEqual(2, received["c"].Count);
        }

        [Test]
        public void TypedPayload_RoundTrips()
        {
            var a = NewClient();
            Move got = default;
            int sender = 0;
            a.Events.On<Move>("move", (id, move) =>
            {
                sender = id;
                got = move;
            });

            a.Events.Send("move", new Move { Position = new Vector3(1, 2, 3), Speed = 7 });
            PollAll();

            Assert.AreEqual(1, sender);
            Assert.AreEqual(new Vector3(1, 2, 3), got.Position);
            Assert.AreEqual(7, got.Speed);
        }

        [Test]
        public void TextPayload_RoundTrips()
        {
            var a = NewClient();
            string got = null;
            a.Events.OnText("chat", (_, text) => got = text);

            a.Events.Send("chat", "नमस्ते 👋");
            PollAll();

            Assert.AreEqual("नमस्ते 👋", got);
        }

        [Test]
        public void MultipleSubscribers_AndDisposeUnsubscribes()
        {
            var a = NewClient();
            int first = 0, second = 0;
            var sub = a.Events.On("ping", _ => first++);
            a.Events.On("ping", _ => second++);

            a.Events.Send("ping");
            PollAll();
            sub.Dispose();
            a.Events.Send("ping");
            PollAll();

            Assert.AreEqual(1, first);
            Assert.AreEqual(2, second);
        }

        [Test]
        public void PayloadTooLarge_Fails_AndNothingIsSent()
        {
            _settings.events.maxPayloadBytes = EventOptions.MinPayloadBytes;
            var a = NewClient();
            int count = 0;
            a.Events.On("big", _ => count++);

            var result = a.Events.Send("big", new string('x', 100));
            PollAll();

            Assert.AreEqual(OneNetErrors.Rpc.PayloadTooLarge, result.Error);
            Assert.AreEqual(0, count);
        }

        [Test]
        public void EmptyName_Fails()
        {
            Assert.AreEqual(OneNetErrors.Rpc.EmptyEventName, NewClient().Events.Send("").Error);
        }

        [Test]
        public void NotConnected_FailsNotAvailable()
        {
            var a = NewClient(join: false);
            Assert.AreEqual(OneNetErrors.Rpc.NotAvailable, a.Events.Send("x").Error);
        }

        [Test]
        public void PlayerTargetWithoutId_Fails()
        {
            var result = NewClient().Events.Send("x", EventTarget.Player(PlayerIds.None));
            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, result.Error);
        }

        [Test]
        public void RateLimit_BlocksThenRecovers()
        {
            _settings.events.maxEventsPerSecond = 2;
            var a = NewClient();

            Assert.IsTrue(a.Events.Send("x").IsSuccess);
            Assert.IsTrue(a.Events.Send("x").IsSuccess);
            Assert.AreEqual(OneNetErrors.Rpc.RateLimited, a.Events.Send("x").Error);

            a.Events.Tick(1.1f);
            Assert.IsTrue(a.Events.Send("x").IsSuccess);
        }

        [Test]
        public void Filter_CanDropEvents()
        {
            var a = NewClient();
            var names = new List<string>();
            a.Events.On("ok", m => names.Add(m.Name));
            a.Events.On("cheat", m => names.Add(m.Name));
            a.Events.SetFilter(m => m.Name != "cheat");

            a.Events.Send("ok");
            a.Events.Send("cheat");
            PollAll();

            CollectionAssert.AreEqual(new[] { "ok" }, names);
        }

        [Test]
        public void ThrowingHandler_DoesNotStopOthers()
        {
            var a = NewClient();
            bool secondRan = false;
            a.Events.On("x", _ => throw new Exception("boom"));
            a.Events.On("x", _ => secondRan = true);

            a.Events.Send("x");
            PollAll();

            Assert.IsTrue(secondRan);
        }

        [Test]
        public void UnsubscribeDuringDispatch_IsSafe()
        {
            var a = NewClient();
            int count = 0;
            IDisposable sub = null;
            sub = a.Events.On("x", _ =>
            {
                count++;
                sub.Dispose();
            });

            a.Events.Send("x");
            a.Events.Send("x");
            PollAll();

            Assert.AreEqual(1, count);
        }

        [Test]
        public void MalformedTypedPayload_SkipsHandler()
        {
            var a = NewClient();
            bool called = false;
            a.Events.On<Move>("move", (_, __) => called = true);

            a.Events.Send("move", "not a move");
            PollAll();

            Assert.IsFalse(called);
        }
    }
}
