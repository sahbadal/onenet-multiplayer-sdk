using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class NetworkTransformTests
    {
        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly MessageRouter Router = new MessageRouter();
            public readonly SyncService Sync = new SyncService();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Sync.Initialize(context);

                var result = Backend.StartAsync(new SessionStartArgs { SessionName = "room" }, CancellationToken.None).Result;
                Assert.IsTrue(result.IsSuccess);
            }

            public void Dispose()
            {
                Sync.Shutdown();
                Router.Shutdown();
                Backend.Dispose();
            }
        }

        private LocalHub _hub;
        private OneNetSettings _settings;
        private Client _owner;
        private Client _viewer;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            OneNetLog.SetSink(new NullSink());
            _hub = new LocalHub();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            _settings.sync.interpolationDelay = 0f;
            _owner = new Client(_hub, _settings);
            _viewer = new Client(_hub, _settings);
            _owner.Backend.Poll(0f);
            _viewer.Backend.Poll(0f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
            _owner.Dispose();
            _viewer.Dispose();
            Object.DestroyImmediate(_settings);
            OneNetLog.ResetToDefaults();
        }

        private NetworkTransform Create(Client client, bool mine, int owner = 1)
        {
            var go = new GameObject("NetworkTransformTest");
            _objects.Add(go);

            var networkTransform = go.AddComponent<NetworkTransform>();
            networkTransform.IdentityOverride = new FakeIdentity { Mine = mine, Owner = owner };
            networkTransform.ServiceOverride = client.Sync;
            return networkTransform;
        }

        private void Deliver()
        {
            _owner.Sync.Tick(0f);
            _viewer.Backend.Poll(0f);
        }

        [Test]
        public void OwnerMovement_ReachesViewer()
        {
            var source = Create(_owner, mine: true);
            var copy = Create(_viewer, mine: false);
            copy.Step(0, 0f);

            source.transform.position = new Vector3(1f, 2f, 3f);
            source.Step(10, 0f);
            Deliver();
            copy.Step(10, 0f);

            Assert.AreEqual(new Vector3(1f, 2f, 3f), copy.transform.position);
        }

        [Test]
        public void NonOwnerSender_IsIgnored()
        {
            var source = Create(_owner, mine: true);
            var copy = Create(_viewer, mine: false, owner: 2);
            copy.Step(0, 0f);

            source.transform.position = new Vector3(5f, 0f, 0f);
            source.Step(10, 0f);
            Deliver();
            copy.Step(10, 0f);

            Assert.AreEqual(Vector3.zero, copy.transform.position);
        }

        [Test]
        public void Unchanged_IsNotResent_UntilKeyframe()
        {
            var source = Create(_owner, mine: true);

            source.Step(10, 0f);
            Assert.AreEqual(1, _owner.Sync.PendingCount);
            _owner.Sync.Tick(0f);

            source.Step(10.1, 0f);
            Assert.AreEqual(0, _owner.Sync.PendingCount);

            source.Step(11.2, 0f);
            Assert.AreEqual(1, _owner.Sync.PendingCount);
        }

        [Test]
        public void SendRate_LimitsCaptures()
        {
            _settings.sync.sendRate = 10;
            var source = Create(_owner, mine: true);

            source.Step(10, 0f);
            _owner.Sync.Tick(0f);
            source.transform.position = Vector3.one;
            source.Step(10.05, 0f);

            Assert.AreEqual(0, _owner.Sync.PendingCount);

            source.Step(10.11, 0f);
            Assert.AreEqual(1, _owner.Sync.PendingCount);
        }

        [Test]
        public void Teleport_SnapsViewer()
        {
            var source = Create(_owner, mine: true);
            var copy = Create(_viewer, mine: false);
            copy.Step(0, 0f);

            source.Step(10, 0f);
            Deliver();
            copy.Step(10, 0f);

            source.Teleport(new Vector3(100f, 0f, 0f), Quaternion.identity);
            source.Step(10.2, 0f);
            Deliver();
            copy.Step(10.2, 0.2f);

            Assert.AreEqual(new Vector3(100f, 0f, 0f), copy.transform.position);
        }
    }
}
