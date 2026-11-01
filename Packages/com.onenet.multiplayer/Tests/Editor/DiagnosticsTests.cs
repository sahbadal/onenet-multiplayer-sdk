using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using OneNet.Editor;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class DiagnosticsTests
    {
        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly MessageRouter Router = new MessageRouter();
            public readonly SessionService Session = new SessionService { ReconnectDelay = _ => TimeSpan.Zero };
            public readonly DiagnosticsService Diagnostics = new DiagnosticsService();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Session.Initialize(context);
                Diagnostics.Initialize(context);

                var task = Session.JoinOrCreateAsync("room");
                Assert.IsTrue(task.IsCompleted && task.Result.IsSuccess);
            }

            public void Dispose()
            {
                Diagnostics.Shutdown();
                Session.Shutdown();
                Router.Shutdown();
                Backend.Dispose();
            }
        }

        private LocalHub _hub;
        private OneNetSettings _settings;
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        [SetUp]
        public void SetUp()
        {
            OneNetLog.SetSink(new NullSink());
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var disposable in _disposables) disposable.Dispose();
            _disposables.Clear();
            Object.DestroyImmediate(_settings);
            OneNetLog.ResetToDefaults();
        }

        private T Track<T>(T disposable) where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }

        private NetworkSimulation Simulation(int latencyMs, int jitterMs = 0, float lossPercent = 0f) =>
            new NetworkSimulation(_settings.diagnostics)
            {
                Enabled = true,
                LatencyMs = latencyMs,
                JitterMs = jitterMs,
                PacketLossPercent = lossPercent
            };

        private (SimulatedBackend simulated, LocalBackend other) SimulatedPair(NetworkSimulation simulation, int seed = 1)
        {
            var simulated = Track(new SimulatedBackend(new LocalBackend(_hub), simulation, seed));
            var other = Track(new LocalBackend(_hub));
            Start(simulated);
            Start(other);
            simulated.Poll(0f);
            return (simulated, other);
        }

        private static void Start(INetworkBackend backend)
        {
            var result = backend.StartAsync(new SessionStartArgs { SessionName = "room" }, CancellationToken.None).Result;
            Assert.IsTrue(result.IsSuccess, result.ToString());
        }

        private static ArraySegment<byte> Bytes(params byte[] values) => new ArraySegment<byte>(values);

        [Test]
        public void Stats_ComputeRatesPerSecondWindow()
        {
            var stats = new NetworkStats();
            stats.RecordSent(100);
            stats.RecordSent(100);
            stats.RecordReceived(50);

            stats.Update(0.5f);
            Assert.AreEqual(0f, stats.BytesSentPerSecond);

            stats.Update(0.5f);
            Assert.AreEqual(200f, stats.BytesSentPerSecond, 0.01f);
            Assert.AreEqual(2f, stats.MessagesSentPerSecond, 0.01f);
            Assert.AreEqual(50f, stats.BytesReceivedPerSecond, 0.01f);
            Assert.AreEqual(200, stats.BytesSent);
        }

        [Test]
        public void Router_CountsSentAndReceived()
        {
            var a = Track(new Client(_hub, _settings));
            var b = Track(new Client(_hub, _settings));
            a.Backend.Poll(0f);
            b.Backend.Poll(0f);

            var writer = a.Router.Begin(MessageChannel.Events);
            writer.WriteString("x");
            int length = writer.Length;
            a.Router.Send(writer, MessageTarget.Others, PlayerIds.None, DeliveryMode.Reliable);
            b.Backend.Poll(0f);

            Assert.AreEqual(1, a.Router.Stats.MessagesSent);
            Assert.AreEqual(length, a.Router.Stats.BytesSent);
            Assert.AreEqual(1, b.Router.Stats.MessagesReceived);
        }

        [Test]
        public void Ping_MeasuresRoundTrip()
        {
            var a = Track(new Client(_hub, _settings));
            var b = Track(new Client(_hub, _settings));
            a.Backend.Poll(0f);
            b.Backend.Poll(0f);

            a.Diagnostics.Tick(1f);
            b.Backend.Poll(0f);
            a.Diagnostics.Tick(0.05f);
            a.Backend.Poll(0f);

            Assert.AreEqual(50, a.Diagnostics.GetPing(2));
            Assert.AreEqual(50, a.Diagnostics.AveragePing);
            Assert.AreEqual(-1, a.Diagnostics.GetPing(99));
        }

        [Test]
        public void Ping_ForgottenWhenPlayerLeaves()
        {
            var a = Track(new Client(_hub, _settings));
            var b = Track(new Client(_hub, _settings));
            a.Backend.Poll(0f);
            b.Backend.Poll(0f);
            a.Diagnostics.Tick(1f);
            b.Backend.Poll(0f);
            a.Backend.Poll(0f);
            Assert.AreNotEqual(-1, a.Diagnostics.GetPing(2));

            Assert.IsTrue(b.Session.LeaveAsync().IsCompleted);
            a.Backend.Poll(0f);

            Assert.AreEqual(-1, a.Diagnostics.GetPing(2));
        }

        [Test]
        public void PingHistory_RecordsSamplesWhileConnected()
        {
            var a = Track(new Client(_hub, _settings));

            for (int i = 0; i < 4; i++) a.Diagnostics.Tick(0.25f);

            Assert.AreEqual(4, a.Diagnostics.PingHistory.Count);
        }

        [Test]
        public void Simulation_DelaysMessagesByLatency()
        {
            var (simulated, other) = SimulatedPair(Simulation(100));
            int received = 0;
            simulated.MessageReceived += (_, __, ___) => received++;

            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(1), DeliveryMode.Reliable);
            simulated.Poll(0.05f);
            Assert.AreEqual(0, received);

            simulated.Poll(0.06f);
            Assert.AreEqual(0, received);

            simulated.Poll(0.05f);
            Assert.AreEqual(1, received);
        }

        [Test]
        public void Simulation_DropsOnlyUnreliable()
        {
            var (simulated, other) = SimulatedPair(Simulation(0, 0, 100f));
            var modes = new List<DeliveryMode>();
            simulated.MessageReceived += (_, __, mode) => modes.Add(mode);

            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(1), DeliveryMode.Unreliable);
            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(2), DeliveryMode.Reliable);
            simulated.Poll(0.01f);

            CollectionAssert.AreEqual(new[] { DeliveryMode.Reliable }, modes);
        }

        [Test]
        public void Simulation_KeepsReliableOrderWithJitter()
        {
            var (simulated, other) = SimulatedPair(Simulation(50, 50), seed: 7);
            var order = new List<byte>();
            simulated.MessageReceived += (_, data, __) => order.Add(data.Array[data.Offset]);

            for (byte i = 0; i < 10; i++)
                other.Send(MessageTarget.Others, PlayerIds.None, Bytes(i), DeliveryMode.Reliable);

            simulated.Poll(0f);
            for (int step = 0; step < 20; step++) simulated.Poll(0.01f);

            CollectionAssert.AreEqual(Enumerable.Range(0, 10).Select(i => (byte)i).ToArray(), order);
        }

        [Test]
        public void Simulation_TurnedOffAtRuntime_FlushesHeldMessagesInOrder()
        {
            var simulation = Simulation(500);
            var (simulated, other) = SimulatedPair(simulation);
            var order = new List<byte>();
            simulated.MessageReceived += (_, data, __) => order.Add(data.Array[data.Offset]);

            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(1), DeliveryMode.Reliable);
            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(2), DeliveryMode.Reliable);
            simulated.Poll(0.01f);
            Assert.IsEmpty(order);

            simulation.Enabled = false;
            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(3), DeliveryMode.Reliable);
            simulated.Poll(0f);

            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, order);
            Assert.AreEqual(0, simulated.PendingCount);
        }

        [Test]
        public void Simulation_Disabled_PassesThroughImmediately()
        {
            var simulation = Simulation(500);
            simulation.Enabled = false;
            var (simulated, other) = SimulatedPair(simulation);
            int received = 0;
            simulated.MessageReceived += (_, __, ___) => received++;

            other.Send(MessageTarget.Others, PlayerIds.None, Bytes(1), DeliveryMode.Reliable);
            simulated.Poll(0f);

            Assert.AreEqual(1, received);
        }

        [Test]
        public void Simulation_ResetToSettings_RestoresDefaults()
        {
            _settings.diagnostics.latencyMs = 250;
            var simulation = Simulation(10);

            simulation.ResetToSettings();

            Assert.AreEqual(250, simulation.LatencyMs);
            Assert.IsFalse(simulation.Enabled);
        }

        [Test]
        public void Lobby_StillFindsRoomList_ThroughSimulation()
        {
            var services = new ServiceRegistry();
            var simulated = Track(new SimulatedBackend(new LocalBackend(_hub), Simulation(0), 1));
            services.Register<INetworkBackend>(simulated);

            var lobby = new LobbyService();
            lobby.Initialize(new OneNetContext(_settings, services));

            Assert.IsTrue(lobby.IsSupported);
            lobby.Shutdown();
        }

        [Test]
        public void DiagnosticsRule_WarnsWhenSimulating_AndFixTurnsItOff()
        {
            _settings.diagnostics.simulate = true;

            var issues = ValidationRunner.Run(_settings, new IValidationRule[] { new DiagnosticsRule() });
            Assert.AreEqual("ON-SETUP-601", issues.Single().Code);

            issues.Single().Fix();
            Assert.IsFalse(_settings.Diagnostics.Simulate);
        }
    }
}
