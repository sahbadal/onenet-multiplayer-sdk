using System;
using System.Collections.Generic;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class ObjectsTests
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
            public readonly ObjectsService Objects = new ObjectsService();
            public readonly List<NetworkEntity> SceneEntities = new List<NetworkEntity>();
            public readonly List<string> Log = new List<string>();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Session.Initialize(context);
                Objects.SceneEntitiesProvider = () => SceneEntities;
                Objects.Initialize(context);

                Objects.Spawned += e => Log.Add("spawned:" + e.NetworkId);
                Objects.Despawned += e => Log.Add("despawned:" + e.NetworkId);
                Objects.OwnerChanged += (e, previous) => Log.Add($"owner:{previous}->{e.OwnerId}");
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

            public NetworkEntity Get(uint networkId)
            {
                Assert.IsTrue(Objects.TryGet(networkId, out var entity), $"Object {networkId} not found.");
                return entity;
            }

            public void Dispose()
            {
                Objects.Shutdown();
                Session.Shutdown();
                Router.Shutdown();
                Backend.Dispose();
            }
        }

        private LocalHub _hub;
        private OneNetSettings _settings;
        private GameObject _prefab;
        private readonly List<Client> _clients = new List<Client>();
        private readonly List<GameObject> _extraObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            OneNetLog.SetSink(new NullSink());
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            _prefab = new GameObject("TestBox");
            _prefab.AddComponent<NetworkEntity>();
            _settings.objects.prefabs.Add(_prefab);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients) client.Dispose();
            _clients.Clear();
            foreach (var go in _extraObjects) if (go != null) Object.DestroyImmediate(go);
            _extraObjects.Clear();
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

        private void PollAll(int rounds = 3)
        {
            for (int i = 0; i < rounds; i++)
                foreach (var client in _clients) client.Backend.Poll(0f);
        }

        private NetworkEntity SpawnOn(Client client, Vector3 position = default)
        {
            var result = client.Objects.Spawn(_prefab, position, Quaternion.identity);
            Assert.IsTrue(result.IsSuccess, result.ToString());
            return result.Value;
        }

        private (Client a, Client b) TwoJoined()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            return (a, b);
        }

        [Test]
        public void Spawn_AppearsOnOtherClient()
        {
            var (a, b) = TwoJoined();

            var original = SpawnOn(a, new Vector3(1f, 2f, 3f));
            PollAll();

            var copy = b.Get(original.NetworkId);
            Assert.AreEqual(1, copy.OwnerId);
            Assert.IsFalse(copy.IsMine);
            Assert.IsTrue(original.IsMine);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), copy.transform.position);
        }

        [Test]
        public void Spawn_BeforeJoin_FailsNotInSession()
        {
            var a = NewClient();
            var result = a.Objects.Spawn(_prefab, Vector3.zero, Quaternion.identity);
            Assert.AreEqual(OneNetErrors.Session.NotInSession, result.Error);
        }

        [Test]
        public void Spawn_UnregisteredPrefab_Fails()
        {
            var (a, _) = TwoJoined();
            var other = new GameObject("NotRegistered");
            _extraObjects.Add(other);
            other.AddComponent<NetworkEntity>();

            var result = a.Objects.Spawn(other, Vector3.zero, Quaternion.identity);

            Assert.AreEqual(OneNetErrors.Objects.PrefabNotRegistered, result.Error);
        }

        [Test]
        public void Despawn_ByOwner_RemovesEverywhere()
        {
            var (a, b) = TwoJoined();
            var original = SpawnOn(a);
            PollAll();
            var copy = b.Get(original.NetworkId);
            uint id = original.NetworkId;

            Assert.IsTrue(a.Objects.Despawn(original).IsSuccess);
            PollAll();

            Assert.IsFalse(a.Objects.TryGet(id, out _));
            Assert.IsFalse(b.Objects.TryGet(id, out _));
            Assert.IsTrue(copy == null);
        }

        [Test]
        public void Despawn_ByNonOwner_FailsNotOwner()
        {
            var (a, b) = TwoJoined();
            var original = SpawnOn(a);
            PollAll();

            var result = b.Objects.Despawn(b.Get(original.NetworkId));

            Assert.AreEqual(OneNetErrors.Objects.NotOwner, result.Error);
        }

        [Test]
        public void LateJoiner_ReceivesExistingObjects()
        {
            var a = NewClient();
            a.Join();
            PollAll();
            var original = SpawnOn(a, new Vector3(4f, 0f, 0f));

            var b = NewClient();
            b.Join();
            PollAll();

            var copy = b.Get(original.NetworkId);
            Assert.AreEqual(new Vector3(4f, 0f, 0f), copy.transform.position);
        }

        [Test]
        public void RequestOwnership_TransfersToRequester()
        {
            var (a, b) = TwoJoined();
            var original = SpawnOn(a);
            PollAll();
            var copy = b.Get(original.NetworkId);

            Assert.IsTrue(copy.RequestOwnership().IsSuccess);
            PollAll();

            Assert.AreEqual(2, original.OwnerId);
            Assert.AreEqual(2, copy.OwnerId);
            Assert.IsTrue(copy.IsMine);
            Assert.IsFalse(original.IsMine);
            CollectionAssert.Contains(a.Log, "owner:1->2");
            CollectionAssert.Contains(b.Log, "owner:1->2");
        }

        [Test]
        public void RequestOwnership_WhenNotAllowed_IsDenied()
        {
            _prefab.GetComponent<NetworkEntity>().allowOwnershipRequests = false;
            var (a, b) = TwoJoined();
            var original = SpawnOn(a);
            PollAll();

            var result = b.Get(original.NetworkId).RequestOwnership();

            Assert.AreEqual(OneNetErrors.Objects.OwnershipDenied, result.Error);
        }

        [Test]
        public void TransferOwnership_ByOwner_UpdatesEveryone()
        {
            var (a, b) = TwoJoined();
            var original = SpawnOn(a);
            PollAll();

            Assert.IsTrue(original.TransferOwnership(2).IsSuccess);
            PollAll();

            Assert.AreEqual(2, b.Get(original.NetworkId).OwnerId);
            Assert.IsTrue(b.Get(original.NetworkId).IsMine);
        }

        [Test]
        public void TransferOwnership_ToUnknownPlayer_Fails()
        {
            var (a, _) = TwoJoined();
            var original = SpawnOn(a);

            Assert.AreEqual(OneNetErrors.Player.UnknownPlayer, original.TransferOwnership(99).Error);
        }

        [Test]
        public void OwnerLeaves_DestroyWithOwner_RemovesObject()
        {
            var (a, b) = TwoJoined();
            var original = SpawnOn(b);
            PollAll();
            var copy = a.Get(original.NetworkId);

            b.Leave();
            PollAll();

            Assert.IsFalse(a.Objects.TryGet(original.NetworkId, out _));
            Assert.IsTrue(copy == null);
        }

        [Test]
        public void OwnerLeaves_KeepObject_AuthorityTakesOver()
        {
            _prefab.GetComponent<NetworkEntity>().destroyWithOwner = false;
            var (a, b) = TwoJoined();
            uint id = SpawnOn(b).NetworkId;
            PollAll();

            b.Leave();
            PollAll();

            var copy = a.Get(id);
            Assert.AreEqual(1, copy.OwnerId);
            Assert.IsTrue(copy.IsMine);
        }

        [Test]
        public void LeavingSession_DestroysSpawnedObjectsLocally()
        {
            var (a, _) = TwoJoined();
            var original = SpawnOn(a);

            a.Leave();

            Assert.AreEqual(0, a.Objects.All.Count);
            Assert.IsTrue(original == null);
        }

        [Test]
        public void SceneObject_IsOwnedByAuthority()
        {
            var a = NewClient();
            var door = new GameObject("Door");
            _extraObjects.Add(door);
            var entity = door.AddComponent<NetworkEntity>();
            a.SceneEntities.Add(entity);

            a.Join();

            Assert.IsTrue(entity.IsSpawned);
            Assert.IsTrue(entity.IsSceneObject);
            Assert.AreEqual(1, entity.OwnerId);
            Assert.IsTrue(entity.IsMine);
            Assert.AreNotEqual(0u, entity.NetworkId & ObjectsService.SceneIdFlag);
        }

        [Test]
        public void SceneId_IsStable_AndPathSensitive()
        {
            var level = new GameObject("Level");
            _extraObjects.Add(level);
            var door = new GameObject("Door");
            door.transform.SetParent(level.transform);

            uint first = ObjectsService.ComputeSceneId(door.transform);
            uint second = ObjectsService.ComputeSceneId(door.transform);
            door.name = "Gate";
            uint renamed = ObjectsService.ComputeSceneId(door.transform);

            Assert.AreEqual(first, second);
            Assert.AreNotEqual(first, renamed);
            Assert.AreNotEqual(0u, first & ObjectsService.SceneIdFlag);
            Assert.AreEqual(0u, first & NetworkPlayer.PlayerIdFlag);
        }
    }
}
