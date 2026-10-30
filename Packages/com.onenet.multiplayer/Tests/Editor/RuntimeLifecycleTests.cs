using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace OneNet.Tests
{
    public class RuntimeLifecycleTests
    {
        private sealed class FakeModule : IOneNetModule, IOneNetTickable
        {
            private readonly string _name;
            private readonly List<string> _log;
            private readonly bool _throwOnInit;

            public FakeModule(string name, int order, List<string> log, bool throwOnInit = false)
            {
                _name = name;
                Order = order;
                _log = log;
                _throwOnInit = throwOnInit;
            }

            public int Order { get; }
            public float TickedTime { get; private set; }

            public void Initialize(OneNetContext context)
            {
                if (_throwOnInit) throw new Exception("boom");
                _log.Add("init:" + _name);
            }

            public void Tick(float deltaTime) => TickedTime += deltaTime;
            public void Shutdown() => _log.Add("stop:" + _name);
        }

        private sealed class Ping { }

        private sealed class ServiceModule : IOneNetModule
        {
            public int Order => 0;
            public void Initialize(OneNetContext context) => context.Services.Register(new Ping());
            public void Shutdown() { }
        }

        private sealed class CountingSink : ILogSink
        {
            public int Errors;

            public void Write(LogLevel level, string module, string message)
            {
                if (level == LogLevel.Error) Errors++;
            }
        }

        private OneNetSettings _settings;
        private CountingSink _sink;
        private List<string> _log;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            _sink = new CountingSink();
            OneNetLog.SetSink(_sink);
            _log = new List<string>();
        }

        [TearDown]
        public void TearDown()
        {
            Multiplayer.Shutdown();
            UnityEngine.Object.DestroyImmediate(_settings);
            OneNetLog.ResetToDefaults();
        }

        private void Init(params IOneNetModule[] modules) =>
            Multiplayer.Initialize(_settings, modules, createRunner: false);

        [Test]
        public void Initialize_SetsReady_AndFiresOnReady()
        {
            bool fired = false;
            Action handler = () => fired = true;
            Multiplayer.OnReady += handler;

            Init();
            Multiplayer.OnReady -= handler;

            Assert.IsTrue(Multiplayer.IsReady);
            Assert.IsTrue(fired);
        }

        [Test]
        public void WhenReady_BeforeInit_RunsOnceOnReady()
        {
            int count = 0;
            Multiplayer.WhenReady(() => count++);

            Init();
            Multiplayer.Shutdown();
            Init();

            Assert.AreEqual(1, count);
        }

        [Test]
        public void WhenReady_AfterInit_RunsImmediately()
        {
            Init();
            bool ran = false;
            Multiplayer.WhenReady(() => ran = true);

            Assert.IsTrue(ran);
        }

        [Test]
        public void Modules_InitInOrder_ShutdownReversed()
        {
            Init(new FakeModule("b", 2, _log), new FakeModule("a", 1, _log));
            Multiplayer.Shutdown();

            CollectionAssert.AreEqual(new[] { "init:a", "init:b", "stop:b", "stop:a" }, _log);
        }

        [Test]
        public void FailingModule_DoesNotBlockOthers_AndIsNotShutDown()
        {
            Init(new FakeModule("bad", 0, _log, throwOnInit: true), new FakeModule("good", 1, _log));
            Multiplayer.Shutdown();

            CollectionAssert.AreEqual(new[] { "init:good", "stop:good" }, _log);
            Assert.AreEqual(1, _sink.Errors);
        }

        [Test]
        public void Tick_ReachesTickableModules()
        {
            var module = new FakeModule("a", 0, _log);
            Init(module);

            Multiplayer.Tick(0.5f);

            Assert.AreEqual(0.5f, module.TickedTime);
        }

        [Test]
        public void Shutdown_ClearsReady_AndFiresOnShutdown()
        {
            Init();
            bool fired = false;
            Action handler = () => fired = true;
            Multiplayer.OnShutdown += handler;

            Multiplayer.Shutdown();
            Multiplayer.OnShutdown -= handler;

            Assert.IsFalse(Multiplayer.IsReady);
            Assert.IsTrue(fired);
        }

        [Test]
        public void GetService_BeforeReady_ThrowsNotReady()
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Multiplayer.GetService<Ping>());
            StringAssert.Contains("ON-CORE-001", ex.Message);
        }

        [Test]
        public void ModuleService_IsResolvableThroughFacade()
        {
            Init(new ServiceModule());
            Assert.IsNotNull(Multiplayer.GetService<Ping>());
        }

        [Test]
        public void ThrowingOnReadyHandler_DoesNotBreakInit()
        {
            Action bad = () => throw new Exception("handler boom");
            Multiplayer.OnReady += bad;

            Init();
            Multiplayer.OnReady -= bad;

            Assert.IsTrue(Multiplayer.IsReady);
            Assert.AreEqual(1, _sink.Errors);
        }
    }
}
