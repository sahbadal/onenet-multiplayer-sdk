using System;
using System.Collections.Generic;
using NUnit.Framework;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class NetVarTests
    {
        private enum Team
        {
            Red,
            Blue
        }

        private struct Stats : INetSerializable
        {
            public int Kills;
            public float Accuracy;

            public void Serialize(NetWriter writer)
            {
                writer.WriteInt(Kills);
                writer.WriteFloat(Accuracy);
            }

            public void Deserialize(NetReader reader)
            {
                Kills = reader.ReadInt();
                Accuracy = reader.ReadFloat();
            }
        }

        private class BaseHolder
        {
            public NetVar<int> Zeta = new NetVar<int>();
        }

        private sealed class DerivedHolder : BaseHolder
        {
            public NetVar<int> Beta = new NetVar<int>();
            public NetVar<int> Alpha = new NetVar<int>();
            public NetVar<int> Missing = null;
        }

        private sealed class NullSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message) { }
        }

        private sealed class Client : IDisposable
        {
            public readonly LocalBackend Backend;
            public readonly MessageRouter Router = new MessageRouter();
            public readonly SessionService Session = new SessionService { ReconnectDelay = _ => TimeSpan.Zero };
            public readonly NetVarService Vars = new NetVarService();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);

                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Session.Initialize(context);
                Vars.Initialize(context);
            }

            public void Join()
            {
                var task = Session.JoinOrCreateAsync("room");
                Assert.IsTrue(task.IsCompleted, "Local join should complete synchronously.");
                Assert.IsTrue(task.Result.IsSuccess, task.Result.ToString());
            }

            public IReadOnlyList<NetVarBinding> Bind(bool mine, int owner, params NetVar[] vars) =>
                Vars.Bind(new FakeIdentity { Mine = mine, Owner = owner }, 0, vars, "Test");

            public void Dispose()
            {
                Vars.Shutdown();
                Session.Shutdown();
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

        private void PollAll(int rounds = 3)
        {
            for (int i = 0; i < rounds; i++)
                foreach (var client in _clients) client.Backend.Poll(0f);
        }

        private static T RoundTrip<T>(T value)
        {
            var writer = new NetWriter();
            NetSerializer<T>.Write(writer, value);
            return NetSerializer<T>.Read(new NetReader(writer.ToSegment()));
        }

        [Test]
        public void Unbound_Set_RaisesChanged_OnlyOnRealChange()
        {
            var hp = new NetVar<int>(100);
            var changes = new List<(int, int)>();
            hp.Changed += (old, now) => changes.Add((old, now));

            hp.Value = 90;
            hp.Value = 90;

            Assert.AreEqual(90, hp.Value);
            Assert.AreEqual(90, (int)hp);
            CollectionAssert.AreEqual(new[] { (100, 90) }, changes);
        }

        [Test]
        public void Serializer_RoundTripsSupportedTypes()
        {
            Assert.AreEqual(true, RoundTrip(true));
            Assert.AreEqual(-42, RoundTrip(-42));
            Assert.AreEqual(3.5f, RoundTrip(3.5f));
            Assert.AreEqual("नमस्ते", RoundTrip("नमस्ते"));
            Assert.IsNull(RoundTrip<string>(null));
            Assert.AreEqual(new Vector3(1, 2, 3), RoundTrip(new Vector3(1, 2, 3)));
            Assert.AreEqual(Quaternion.Euler(10, 20, 30), RoundTrip(Quaternion.Euler(10, 20, 30)));
            Assert.AreEqual(new Color(0.1f, 0.2f, 0.3f, 0.4f), RoundTrip(new Color(0.1f, 0.2f, 0.3f, 0.4f)));
            Assert.AreEqual(Team.Blue, RoundTrip(Team.Blue));

            var stats = RoundTrip(new Stats { Kills = 7, Accuracy = 0.5f });
            Assert.AreEqual(7, stats.Kills);
            Assert.AreEqual(0.5f, stats.Accuracy);
        }

        [Test]
        public void UnsupportedType_ThrowsClearError()
        {
            var ex = Assert.Throws<NotSupportedException>(() => new NetVar<List<int>>());
            StringAssert.Contains("INetSerializable", ex.Message);
        }

        [Test]
        public void OwnerChange_ReachesViewer()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            var source = new NetVar<int>();
            var copy = new NetVar<int>();
            var changes = new List<(int, int)>();
            copy.Changed += (old, now) => changes.Add((old, now));
            a.Bind(true, 1, source);
            b.Bind(false, 1, copy);

            source.Value = 5;
            a.Vars.Tick(0f);
            PollAll();

            Assert.AreEqual(5, copy.Value);
            CollectionAssert.AreEqual(new[] { (0, 5) }, changes);
        }

        [Test]
        public void NonOwnerSet_IsIgnored()
        {
            var b = NewClient();
            var copy = new NetVar<int>();
            b.Bind(false, 1, copy);

            copy.Value = 9;

            Assert.AreEqual(0, copy.Value);
            Assert.AreEqual(0, b.Vars.DirtyCount);
        }

        [Test]
        public void UpdateFromNonOwner_IsIgnored()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            var source = new NetVar<int>();
            var copy = new NetVar<int>();
            a.Bind(true, 1, source);
            b.Bind(false, 2, copy);

            source.Value = 5;
            a.Vars.Tick(0f);
            PollAll();

            Assert.AreEqual(0, copy.Value);
        }

        [Test]
        public void ManyChangesInOneTick_SendOnlyLatest()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            var source = new NetVar<int>();
            var copy = new NetVar<int>();
            int changeCount = 0;
            copy.Changed += (_, __) => changeCount++;
            a.Bind(true, 1, source);
            b.Bind(false, 1, copy);

            source.Value = 1;
            source.Value = 2;
            source.Value = 3;
            Assert.AreEqual(1, a.Vars.DirtyCount);

            a.Vars.Tick(0f);
            PollAll();

            Assert.AreEqual(3, copy.Value);
            Assert.AreEqual(1, changeCount);
        }

        [Test]
        public void LateJoiner_ReceivesCurrentValues()
        {
            var a = NewClient();
            a.Join();
            PollAll();
            var source = new NetVar<string>();
            a.Bind(true, 1, source);
            source.Value = "ready";
            a.Vars.Tick(0f);

            var b = NewClient();
            var copy = new NetVar<string>();
            b.Bind(false, 1, copy);
            b.Join();
            PollAll();

            Assert.AreEqual("ready", copy.Value);
        }

        [Test]
        public void Unbind_StopsUpdates()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            var source = new NetVar<int>();
            var copy = new NetVar<int>();
            a.Bind(true, 1, source);
            var copyBindings = b.Bind(false, 1, copy);

            b.Vars.Unbind(copyBindings);
            source.Value = 5;
            a.Vars.Tick(0f);
            PollAll();

            Assert.AreEqual(0, copy.Value);
            Assert.IsFalse(copy.IsBound);
        }

        [Test]
        public void StructPayload_SyncsOverNetwork()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();

            var source = new NetVar<Stats>();
            var copy = new NetVar<Stats>();
            a.Bind(true, 1, source);
            b.Bind(false, 1, copy);

            source.Value = new Stats { Kills = 3, Accuracy = 0.75f };
            a.Vars.Tick(0f);
            PollAll();

            Assert.AreEqual(3, copy.Value.Kills);
            Assert.AreEqual(0.75f, copy.Value.Accuracy);
        }

        [Test]
        public void Reflection_OrdersBaseFirst_ThenByName_AndKeepsNullSlots()
        {
            var holder = new DerivedHolder();
            var vars = NetVarReflection.Collect(holder);

            Assert.AreEqual(4, vars.Count);
            Assert.AreSame(holder.Zeta, vars[0]);
            Assert.AreSame(holder.Alpha, vars[1]);
            Assert.AreSame(holder.Beta, vars[2]);
            Assert.IsNull(vars[3]);
        }
    }
}
