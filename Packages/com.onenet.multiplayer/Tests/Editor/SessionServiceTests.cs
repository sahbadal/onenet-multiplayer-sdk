using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using UnityEngine.TestTools;

namespace OneNet.Tests
{
    public class SessionServiceTests
    {
        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly INetworkBackend Backend;
            public readonly SessionService Session;
            public readonly List<SessionState> States = new List<SessionState>();
            public readonly List<int> Joined = new List<int>();
            public readonly List<int> LeftPlayers = new List<int>();
            public readonly List<OneNetError> Errors = new List<OneNetError>();
            public readonly List<DisconnectReason> LeftReasons = new List<DisconnectReason>();
            public int ReconnectedCount;

            public Client(INetworkBackend backend, OneNetSettings settings)
            {
                Backend = backend;
                var services = new ServiceRegistry();
                services.Register(backend);

                Session = new SessionService { ReconnectDelay = _ => TimeSpan.Zero };
                Session.Initialize(new OneNetContext(settings, services));

                Session.StateChanged += s => States.Add(s);
                Session.PlayerJoined += id => Joined.Add(id);
                Session.PlayerLeft += id => LeftPlayers.Add(id);
                Session.Failed += e => Errors.Add(e);
                Session.Left += r => LeftReasons.Add(r);
                Session.Reconnected += () => ReconnectedCount++;
            }

            public LocalBackend Local => (LocalBackend)Backend;

            public void Dispose()
            {
                Session.Shutdown();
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
            _settings.session.reconnectAttempts = 2;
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

        private Client NewClient(INetworkBackend backend = null)
        {
            var client = new Client(backend ?? new LocalBackend(_hub), _settings);
            _clients.Add(client);
            return client;
        }

        private void PollAll()
        {
            foreach (var client in _clients) client.Backend.Poll(0f);
        }

        private static IEnumerator Wait(Task task, float timeoutSeconds = 5f)
        {
            float end = Time.realtimeSinceStartup + timeoutSeconds;
            while (!task.IsCompleted)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Task did not complete in time.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator JoinOrCreate_Connects_AndFiresStates()
        {
            var c = NewClient();
            var task = c.Session.JoinOrCreateAsync("room");
            yield return Wait(task);

            Assert.IsTrue(task.Result.IsSuccess);
            Assert.AreEqual(SessionState.Connected, c.Session.State);
            Assert.AreEqual("room", c.Session.Name);
            Assert.IsTrue(c.Session.IsHost);
            Assert.AreEqual(1, c.Session.LocalPlayerId);
            CollectionAssert.AreEqual(new[] { SessionState.Connecting, SessionState.Connected }, c.States);
        }

        [UnityTest]
        public IEnumerator NoName_UsesRandomName()
        {
            var c = NewClient();
            var task = c.Session.JoinOrCreateAsync();
            yield return Wait(task);

            StringAssert.StartsWith("room-", c.Session.Name);
        }

        [UnityTest]
        public IEnumerator JoinMissingRoom_Fails_AndReturnsToIdle()
        {
            var c = NewClient();
            var task = c.Session.JoinAsync("missing");
            yield return Wait(task);

            Assert.AreEqual(OneNetErrors.Session.RoomNotFound, task.Result.Error);
            Assert.AreEqual(SessionState.Idle, c.Session.State);
            CollectionAssert.AreEqual(new[] { OneNetErrors.Session.RoomNotFound }, c.Errors);
        }

        [UnityTest]
        public IEnumerator JoinWhileConnected_FailsAlreadyActive()
        {
            var c = NewClient();
            yield return Wait(c.Session.JoinOrCreateAsync("room"));

            var second = c.Session.JoinOrCreateAsync("other");
            yield return Wait(second);

            Assert.AreEqual(OneNetErrors.Session.AlreadyActive, second.Result.Error);
            Assert.AreEqual("room", c.Session.Name);
        }

        [UnityTest]
        public IEnumerator Leave_ReturnsToIdle_WithRequestedReason()
        {
            var c = NewClient();
            yield return Wait(c.Session.JoinOrCreateAsync("room"));
            yield return Wait(c.Session.LeaveAsync());

            Assert.AreEqual(SessionState.Idle, c.Session.State);
            Assert.IsNull(c.Session.Name);
            CollectionAssert.AreEqual(new[] { DisconnectReason.Requested }, c.LeftReasons);
            Assert.IsEmpty(c.Errors);
        }

        [UnityTest]
        public IEnumerator Players_AreTrackedAcrossClients()
        {
            var a = NewClient();
            var b = NewClient();
            yield return Wait(a.Session.JoinOrCreateAsync("room"));
            yield return Wait(b.Session.JoinOrCreateAsync("room"));
            PollAll();

            CollectionAssert.AreEqual(new[] { 1, 2 }, a.Session.Players);
            CollectionAssert.AreEqual(new[] { 1, 2 }, b.Session.Players);

            yield return Wait(b.Session.LeaveAsync());
            PollAll();

            CollectionAssert.AreEqual(new[] { 1 }, a.Session.Players);
            CollectionAssert.Contains(a.LeftPlayers, 2);
        }

        [UnityTest]
        public IEnumerator PrivateRoom_CodeRoundTrip()
        {
            var a = NewClient();
            var b = NewClient();

            var create = a.Session.CreatePrivateAsync();
            yield return Wait(create);
            Assert.IsTrue(create.Result.IsSuccess);
            string code = create.Result.Value;
            Assert.IsTrue(RoomCodes.IsValid(code));
            Assert.AreEqual(code, a.Session.Code);

            var join = b.Session.JoinByCodeAsync(code.ToLowerInvariant());
            yield return Wait(join);

            Assert.IsTrue(join.Result.IsSuccess);
            Assert.AreEqual(code, b.Session.Code);
        }

        [UnityTest]
        public IEnumerator JoinByCode_Invalid_FailsInvalidName()
        {
            var c = NewClient();
            var task = c.Session.JoinByCodeAsync("abc");
            yield return Wait(task);

            Assert.AreEqual(OneNetErrors.Session.InvalidName, task.Result.Error);
        }

        [UnityTest]
        public IEnumerator ConnectionLost_AutoReconnects()
        {
            var a = NewClient();
            var b = NewClient();
            yield return Wait(a.Session.JoinOrCreateAsync("room"));
            yield return Wait(b.Session.JoinOrCreateAsync("room"));
            PollAll();

            b.Local.SimulateDisconnect(DisconnectReason.ConnectionLost);

            float end = Time.realtimeSinceStartup + 5f;
            while (b.Session.State != SessionState.Connected && Time.realtimeSinceStartup < end) yield return null;

            Assert.AreEqual(SessionState.Connected, b.Session.State);
            Assert.AreEqual(1, b.ReconnectedCount);
            Assert.AreEqual("room", b.Session.Name);
            Assert.IsEmpty(b.Errors);
        }

        [UnityTest]
        public IEnumerator ConnectionLost_WithoutReconnect_EndsWithError()
        {
            _settings.session.autoReconnect = false;
            var c = NewClient();
            yield return Wait(c.Session.JoinOrCreateAsync("room"));

            c.Local.SimulateDisconnect(DisconnectReason.ConnectionLost);

            Assert.AreEqual(SessionState.Idle, c.Session.State);
            CollectionAssert.AreEqual(new[] { DisconnectReason.ConnectionLost }, c.LeftReasons);
            CollectionAssert.Contains(c.Errors, OneNetErrors.Session.Disconnected);
        }

        [UnityTest]
        public IEnumerator NoBackend_FailsNoBackend()
        {
            var session = new SessionService();
            session.Initialize(new OneNetContext(_settings, new ServiceRegistry()));

            var task = session.JoinAsync("room");
            yield return Wait(task);

            Assert.AreEqual(OneNetErrors.Core.NoBackend, task.Result.Error);
            session.Shutdown();
        }

        [UnityTest]
        public IEnumerator HangingBackend_TimesOut()
        {
            _settings.session.connectTimeoutSeconds = 1f;
            var c = NewClient(new HangingBackend());

            var task = c.Session.JoinOrCreateAsync("room");
            yield return Wait(task, 5f);

            Assert.AreEqual(OneNetErrors.Session.Timeout, task.Result.Error);
            Assert.AreEqual(SessionState.Idle, c.Session.State);
        }

        [UnityTest]
        public IEnumerator LeaveWhileConnecting_ReturnsCancelled()
        {
            var c = NewClient(new HangingBackend());

            var join = c.Session.JoinOrCreateAsync("room");
            yield return null;
            var leave = c.Session.LeaveAsync();
            yield return Wait(join);
            yield return Wait(leave);

            Assert.AreEqual(OneNetErrors.Session.Cancelled, join.Result.Error);
            Assert.AreEqual(SessionState.Idle, c.Session.State);
            Assert.IsEmpty(c.LeftReasons);
        }

        [Test]
        public void RoomCodes_GenerateValid_AndNormalize()
        {
            for (int i = 0; i < 50; i++) Assert.IsTrue(RoomCodes.IsValid(RoomCodes.Generate()));

            Assert.AreEqual("ABC234", RoomCodes.Normalize("  abc234 "));
            Assert.IsFalse(RoomCodes.IsValid("ABC10O"));
        }

        [Test]
        public void Facade_Session_RequiresReady()
        {
            Multiplayer.Initialize(_settings, new IOneNetModule[] { new SessionService() }, false);
            Assert.IsNotNull(Multiplayer.Session);

            Multiplayer.Shutdown();
            Assert.Throws<InvalidOperationException>(() => { var _ = Multiplayer.Session; });
        }
    }
}
