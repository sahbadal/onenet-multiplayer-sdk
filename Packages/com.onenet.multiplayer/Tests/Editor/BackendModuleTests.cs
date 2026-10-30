using NUnit.Framework;
using UnityEngine;

namespace OneNet.Tests
{
    public class BackendModuleTests
    {
        private sealed class CountingSink : ILogSink
        {
            public int Warnings;

            public void Write(LogLevel level, string module, string message)
            {
                if (level == LogLevel.Warning) Warnings++;
            }
        }

        private OneNetSettings _settings;
        private CountingSink _sink;

        [SetUp]
        public void SetUp()
        {
            BackendRegistry.ResetForTests();
            _settings = ScriptableObject.CreateInstance<OneNetSettings>();
            _sink = new CountingSink();
            OneNetLog.SetSink(_sink);
        }

        [TearDown]
        public void TearDown()
        {
            Multiplayer.Shutdown();
            Object.DestroyImmediate(_settings);
            BackendRegistry.Rediscover();
            OneNetLog.ResetToDefaults();
        }

        private void Init() => Multiplayer.Initialize(_settings, new IOneNetModule[] { new BackendModule() }, false);

        [Test]
        public void Backend_IsCreated_Polled_AndDisposed()
        {
            var factory = new FakeBackendFactory("fake", 100);
            BackendRegistry.Register(factory);

            Init();
            Assert.AreEqual("fake", Multiplayer.BackendId);

            Multiplayer.Tick(0.25f);
            Assert.AreEqual(0.25f, factory.LastCreated.PolledTime);

            Multiplayer.Shutdown();
            Assert.IsTrue(factory.LastCreated.Disposed);
        }

        [Test]
        public void Supports_And_GetNative_UseActiveBackend()
        {
            var factory = new FakeBackendFactory("fake", 100,
                capabilities: BackendCapabilities.SharedMode | BackendCapabilities.RoomList);
            BackendRegistry.Register(factory);

            Init();

            Assert.IsTrue(Multiplayer.Supports(BackendCapabilities.RoomList));
            Assert.IsFalse(Multiplayer.Supports(BackendCapabilities.Prediction));
            Assert.AreSame(factory.LastCreated, Multiplayer.GetNative<FakeBackend>());
        }

        [Test]
        public void NoBackend_StillReady_WithWarning()
        {
            Init();

            Assert.IsTrue(Multiplayer.IsReady);
            Assert.IsNull(Multiplayer.BackendId);
            Assert.IsFalse(Multiplayer.Supports(BackendCapabilities.SharedMode));
            Assert.AreEqual(1, _sink.Warnings);
        }
    }
}
