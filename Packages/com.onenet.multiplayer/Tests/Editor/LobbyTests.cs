using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class LobbyTests
    {
        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly SessionService Session = new SessionService { ReconnectDelay = _ => TimeSpan.Zero };
            public readonly LobbyService Lobby = new LobbyService();
            public int RoomUpdates;

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Session.Initialize(context);
                Lobby.Initialize(context);
                Lobby.RoomsChanged += _ => RoomUpdates++;
            }

            public void Dispose()
            {
                Lobby.Shutdown();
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
            OneNetLog.SetSink(new NullSink());
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients) client.Dispose();
            _clients.Clear();
            Object.DestroyImmediate(_settings);
            OneNetLog.ResetToDefaults();
        }

        private Client NewClient()
        {
            var client = new Client(_hub, _settings);
            _clients.Add(client);
            return client;
        }

        private void PollAll(int rounds = 2)
        {
            for (int i = 0; i < rounds; i++)
                foreach (var client in _clients) client.Backend.Poll(0f);
        }

        private static T Run<T>(Task<T> task)
        {
            Assert.IsTrue(task.IsCompleted, "Local operations should complete synchronously.");
            return task.Result;
        }

        private static Dictionary<string, string> Props(params string[] pairs)
        {
            var result = new Dictionary<string, string>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) result[pairs[i]] = pairs[i + 1];
            return result;
        }

        private static RoomOptions Room(string name, int maxPlayers = 0, params string[] properties)
        {
            var options = new RoomOptions { Name = name, MaxPlayers = maxPlayers };
            foreach (var pair in Props(properties)) options.Properties[pair.Key] = pair.Value;
            return options;
        }

        [Test]
        public void QuickMatch_NoRooms_CreatesRoomWithFilters()
        {
            var a = NewClient();

            Assert.IsTrue(Run(a.Session.QuickMatchAsync(Props("mode", "duel"))).IsSuccess);

            StringAssert.StartsWith("room-", a.Session.Name);
            Assert.IsTrue(_hub.TryGetRoom(a.Session.Name, out var room));
            Assert.AreEqual("duel", room.Properties["mode"]);
        }

        [Test]
        public void QuickMatch_JoinsOnlyMatchingRooms()
        {
            var a = NewClient();
            var b = NewClient();
            var c = NewClient();
            Assert.IsTrue(Run(a.Session.CreateRoomAsync(Room("duel-1", 0, "mode", "duel"))).IsSuccess);

            Assert.IsTrue(Run(b.Session.QuickMatchAsync(Props("mode", "duel"))).IsSuccess);
            var miss = Run(c.Session.QuickMatchAsync(Props("mode", "ffa"), createIfNone: false));

            Assert.AreEqual("duel-1", b.Session.Name);
            Assert.AreEqual(OneNetErrors.Session.RoomNotFound, miss.Error);
            Assert.AreEqual(SessionState.Idle, c.Session.State);
        }

        [Test]
        public void QuickMatch_SkipsFullAndPrivateRooms()
        {
            var a = NewClient();
            var b = NewClient();
            var c = NewClient();
            Assert.IsTrue(Run(a.Session.CreateRoomAsync(Room("full", 1))).IsSuccess);
            Assert.IsTrue(Run(b.Session.CreatePrivateAsync()).IsSuccess);

            var result = Run(c.Session.QuickMatchAsync(createIfNone: false));

            Assert.AreEqual(OneNetErrors.Session.RoomNotFound, result.Error);
        }

        [Test]
        public void QuickMatch_PrefersFullestRoom()
        {
            var a = NewClient();
            var b = NewClient();
            var c = NewClient();
            var d = NewClient();
            Run(a.Session.CreateRoomAsync(Room("quiet")));
            Run(b.Session.CreateRoomAsync(Room("busy")));
            Run(c.Session.JoinAsync("busy"));

            Assert.IsTrue(Run(d.Session.QuickMatchAsync()).IsSuccess);
            Assert.AreEqual("busy", d.Session.Name);
        }

        [Test]
        public void CreateRoom_TooManyProperties_Fails()
        {
            var a = NewClient();
            var options = new RoomOptions { Name = "big" };
            for (int i = 0; i < RoomProperties.MaxCount + 1; i++) options.Properties["k" + i] = "v";

            var result = Run(a.Session.CreateRoomAsync(options));

            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, result.Error);
            Assert.AreEqual(SessionState.Idle, a.Session.State);
        }

        [Test]
        public void QuickMatch_Reconnect_ReturnsToSameRoom()
        {
            var a = NewClient();
            var b = NewClient();
            Assert.IsTrue(Run(a.Session.QuickMatchAsync()).IsSuccess);
            string room = a.Session.Name;
            Run(b.Session.JoinAsync(room));
            PollAll();

            a.Backend.SimulateDisconnect(DisconnectReason.ConnectionLost);

            Assert.AreEqual(SessionState.Connected, a.Session.State);
            Assert.AreEqual(room, a.Session.Name);
        }

        [Test]
        public void Lobby_ListsRooms_AndUpdatesLive()
        {
            var host = NewClient();
            var browser = NewClient();
            Run(host.Session.CreateRoomAsync(Room("alpha", 0, "map", "city")));

            Assert.IsTrue(Run(browser.Lobby.StartBrowsingAsync()).IsSuccess);
            PollAll();

            Assert.AreEqual(1, browser.Lobby.Rooms.Count);
            Assert.AreEqual("alpha", browser.Lobby.Rooms[0].Name);
            Assert.AreEqual(1, browser.Lobby.Rooms[0].PlayerCount);
            Assert.AreEqual("city", browser.Lobby.Rooms[0].GetProperty("map"));

            var joiner = NewClient();
            Run(joiner.Session.JoinAsync("alpha"));
            PollAll();

            Assert.AreEqual(2, browser.Lobby.Rooms[0].PlayerCount);
            Assert.GreaterOrEqual(browser.RoomUpdates, 2);
        }

        [Test]
        public void Lobby_HidesPrivateAndFullRooms()
        {
            var a = NewClient();
            var b = NewClient();
            var browser = NewClient();
            Run(a.Session.CreatePrivateAsync());
            Run(b.Session.CreateRoomAsync(Room("full", 1)));

            Run(browser.Lobby.StartBrowsingAsync());
            PollAll();

            Assert.AreEqual(0, browser.Lobby.Rooms.Count);
        }

        [Test]
        public void Lobby_WhileInSession_FailsAlreadyActive()
        {
            var a = NewClient();
            Run(a.Session.JoinOrCreateAsync("room"));

            Assert.AreEqual(OneNetErrors.Session.AlreadyActive, Run(a.Lobby.StartBrowsingAsync()).Error);
        }

        [Test]
        public void JoiningSession_StopsBrowsing()
        {
            var host = NewClient();
            var browser = NewClient();
            Run(host.Session.CreateRoomAsync(Room("alpha")));
            Run(browser.Lobby.StartBrowsingAsync());
            Assert.IsTrue(browser.Lobby.IsBrowsing);

            Run(browser.Session.JoinAsync("alpha"));

            Assert.IsFalse(browser.Lobby.IsBrowsing);
        }

        [Test]
        public void Lobby_UnsupportedBackend_FailsNotSupported()
        {
            var services = new ServiceRegistry();
            services.Register<INetworkBackend>(new FakeBackend("fake", BackendCapabilities.SharedMode));
            var lobby = new LobbyService();
            lobby.Initialize(new OneNetContext(_settings, services));

            Assert.IsFalse(lobby.IsSupported);
            Assert.AreEqual(OneNetErrors.Core.NotSupported, Run(lobby.StartBrowsingAsync()).Error);
            lobby.Shutdown();
        }
    }
}
