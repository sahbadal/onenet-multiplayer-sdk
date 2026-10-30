using System;
using System.Collections.Generic;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class PlayersTests
    {
        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class FixedSpawnPoints : ISpawnPointProvider
        {
            public Pose GetSpawnPose(PlayerInfo player) =>
                new Pose(new Vector3(player.Id * 10f, 0f, 0f), Quaternion.identity);
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly MessageRouter Router = new MessageRouter();
            public readonly SessionService Session = new SessionService { ReconnectDelay = _ => TimeSpan.Zero };
            public readonly PlayersService Players = new PlayersService();
            public readonly List<string> Log = new List<string>();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Session.Initialize(context);
                Players.Initialize(context);

                Players.PlayerJoined += p => Log.Add("join:" + p.Id);
                Players.PlayerLeft += p => Log.Add("left:" + p.Id);
                Players.PlayerUpdated += p => Log.Add("update:" + p.Id);
                Players.AvatarSpawned += p => Log.Add("spawn:" + p.Id);
                Players.AvatarDespawned += p => Log.Add("despawn:" + p.Id);
            }

            public void Join(string room = "room")
            {
                var task = Session.JoinOrCreateAsync(room);
                Assert.IsTrue(task.IsCompleted, "Local join should complete synchronously.");
                Assert.IsTrue(task.Result.IsSuccess, task.Result.ToString());
            }

            public void Leave()
            {
                var task = Session.LeaveAsync();
                Assert.IsTrue(task.IsCompleted, "Local leave should complete synchronously.");
            }

            public PlayerInfo Get(int playerId)
            {
                Assert.IsTrue(Players.TryGet(playerId, out var player), $"Player {playerId} not found.");
                return player;
            }

            public void Dispose()
            {
                Players.Shutdown();
                Session.Shutdown();
                Router.Shutdown();
                Backend.Dispose();
            }
        }

        private LocalHub _hub;
        private OneNetSettings _settings;
        private GameObject _prefab;
        private readonly List<Client> _clients = new List<Client>();

        [SetUp]
        public void SetUp()
        {
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            _prefab = new GameObject("TestPlayerPrefab");
            _settings.player.playerPrefab = _prefab;
            OneNetLog.SetSink(new NullSink());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients) client.Dispose();
            _clients.Clear();
            Object.DestroyImmediate(_prefab);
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

        [Test]
        public void Join_CreatesLocalPlayer_WithAvatar()
        {
            var a = NewClient();
            a.Join();

            var local = a.Players.Local;
            Assert.IsNotNull(local);
            Assert.IsTrue(local.IsLocal);
            Assert.AreEqual("Player 1", local.Nickname);
            Assert.IsTrue(local.Avatar != null);

            var marker = local.Avatar.GetComponent<NetworkPlayer>();
            Assert.IsTrue(marker.IsLocal);
            Assert.AreEqual(1, marker.PlayerId);
            CollectionAssert.AreEqual(new[] { "join:1", "spawn:1" }, a.Log);
        }

        [Test]
        public void TwoClients_SeeEachOther_WithAvatars()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            Assert.AreEqual(2, a.Players.Count);
            Assert.AreEqual(2, b.Players.Count);
            Assert.IsTrue(a.Get(2).Avatar != null);
            Assert.IsTrue(b.Get(1).Avatar != null);
            Assert.IsFalse(a.Get(2).Avatar.GetComponent<NetworkPlayer>().IsLocal);
            Assert.IsFalse(a.Get(2).IsLocal);
        }

        [Test]
        public void NicknameSetBeforeJoin_SyncsToOthers()
        {
            var a = NewClient();
            var b = NewClient();
            Assert.IsTrue(a.Players.SetNickname("  Alice ").IsSuccess);

            a.Join();
            b.Join();
            PollAll();

            Assert.AreEqual("Alice", a.Players.Local.Nickname);
            Assert.AreEqual("Alice", b.Get(1).Nickname);
        }

        [Test]
        public void NicknameChangedAfterJoin_SyncsToOthers()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            b.Players.SetNickname("Bob");
            PollAll();

            Assert.AreEqual("Bob", a.Get(2).Nickname);
        }

        [Test]
        public void Property_SyncsAndCanBeRemoved()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            b.Log.Clear();

            a.Players.SetProperty("team", "red");
            PollAll();

            Assert.AreEqual("red", b.Get(1).GetProperty("team"));
            CollectionAssert.Contains(b.Log, "update:1");

            a.Players.SetProperty("team", null);
            PollAll();

            Assert.IsNull(b.Get(1).GetProperty("team"));
        }

        [Test]
        public void PropertySetBeforeJoin_IsInSnapshot()
        {
            var a = NewClient();
            var b = NewClient();
            a.Players.SetProperty("skin", "blue");

            a.Join();
            b.Join();
            PollAll();

            Assert.AreEqual("blue", b.Get(1).GetProperty("skin"));
        }

        [Test]
        public void InvalidValues_AreRejected()
        {
            var a = NewClient();

            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, a.Players.SetNickname(" ").Error);
            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, a.Players.SetNickname(new string('x', 40)).Error);
            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, a.Players.SetProperty("", "x").Error);
            Assert.AreEqual(OneNetErrors.Core.InvalidArgument, a.Players.SetProperty("k", new string('x', 300)).Error);
        }

        [Test]
        public void RemotePlayerLeaves_IsRemoved_AndAvatarDestroyed()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            var avatarOfBOnA = a.Get(2).Avatar;

            b.Leave();
            PollAll();

            Assert.AreEqual(1, a.Players.Count);
            Assert.IsFalse(a.Players.TryGet(2, out _));
            Assert.IsTrue(avatarOfBOnA == null);
            CollectionAssert.Contains(a.Log, "left:2");
        }

        [Test]
        public void AutoDespawnOff_KeepsAvatarOfLeavingPlayer()
        {
            _settings.player.autoDespawn = false;
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            var avatarOfBOnA = a.Get(2).Avatar;

            b.Leave();
            PollAll();

            Assert.IsFalse(a.Players.TryGet(2, out _));
            Assert.IsTrue(avatarOfBOnA != null);
            Object.DestroyImmediate(avatarOfBOnA);
        }

        [Test]
        public void LeavingSession_ClearsEverything()
        {
            var a = NewClient();
            a.Join();
            var avatar = a.Players.Local.Avatar;

            a.Leave();

            Assert.AreEqual(0, a.Players.Count);
            Assert.IsNull(a.Players.Local);
            Assert.IsTrue(avatar == null);
        }

        [Test]
        public void AutoSpawnOff_SpawnsOnlyOnRequest()
        {
            _settings.player.autoSpawn = false;
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            Assert.IsTrue(a.Players.Local.Avatar == null);
            Assert.IsTrue(a.Get(2).Avatar == null);

            b.Players.SpawnLocalAvatar();
            PollAll();

            Assert.IsTrue(b.Players.Local.Avatar != null);
            Assert.IsTrue(a.Get(2).Avatar != null);

            b.Players.DespawnLocalAvatar();
            PollAll();

            Assert.IsTrue(b.Players.Local.Avatar == null);
            Assert.IsTrue(a.Get(2).Avatar == null);
        }

        [Test]
        public void MissingPrefab_NoAvatar_NoCrash()
        {
            _settings.player.playerPrefab = null;
            var a = NewClient();
            a.Join();

            Assert.IsNotNull(a.Players.Local);
            Assert.IsTrue(a.Players.Local.Avatar == null);
        }

        [Test]
        public void CustomSpawnPoints_AreUsed()
        {
            var a = NewClient();
            a.Players.SpawnPoints = new FixedSpawnPoints();
            a.Join();

            Assert.AreEqual(new Vector3(10f, 0f, 0f), a.Players.Local.Avatar.transform.position);
        }

        [Test]
        public void Reconnect_RecreatesLocalPlayer_AndKeepsProfile()
        {
            var a = NewClient();
            var b = NewClient();
            b.Players.SetNickname("Bob");
            a.Join();
            b.Join();
            PollAll();

            b.Backend.SimulateDisconnect(DisconnectReason.ConnectionLost);
            PollAll();

            Assert.AreEqual(SessionState.Connected, b.Session.State);
            Assert.IsNotNull(b.Players.Local);
            Assert.AreEqual("Bob", b.Players.Local.Nickname);
            Assert.IsTrue(b.Players.Local.Avatar != null);
            Assert.IsTrue(a.Players.TryGet(b.Players.Local.Id, out var bOnA));
            Assert.AreEqual("Bob", bOnA.Nickname);
        }
    }
}
