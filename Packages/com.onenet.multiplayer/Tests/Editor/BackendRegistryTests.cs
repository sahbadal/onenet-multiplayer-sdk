using System;
using NUnit.Framework;

namespace OneNet.Tests
{
    public class BackendRegistryTests
    {
        [SetUp]
        public void SetUp() => BackendRegistry.ResetForTests();

        [TearDown]
        public void TearDown() => BackendRegistry.Rediscover();

        [Test]
        public void Resolve_ById_IsCaseInsensitive()
        {
            var fake = new FakeBackendFactory("fusion", 100);
            BackendRegistry.Register(fake);

            var result = BackendRegistry.Resolve("FUSION");

            Assert.IsTrue(result.IsSuccess);
            Assert.AreSame(fake, result.Value);
        }

        [Test]
        public void Resolve_Auto_PicksHighestPriorityAvailable()
        {
            BackendRegistry.Register(new FakeBackendFactory("low", 10));
            BackendRegistry.Register(new FakeBackendFactory("best-but-missing", 100, available: false));
            BackendRegistry.Register(new FakeBackendFactory("mid", 50));

            var result = BackendRegistry.Resolve(GeneralOptions.AutoBackend);

            Assert.AreEqual("mid", result.Value.Id);
        }

        [Test]
        public void Resolve_Auto_WithNoBackends_FailsNoBackend()
        {
            var result = BackendRegistry.Resolve("auto");

            Assert.IsTrue(result.IsFailure);
            Assert.AreEqual(OneNetErrors.Core.NoBackend, result.Error);
        }

        [Test]
        public void Resolve_Unknown_FailsWithDetail()
        {
            var result = BackendRegistry.Resolve("mirror");

            Assert.AreEqual(OneNetErrors.Core.NoBackend, result.Error);
            StringAssert.Contains("mirror", result.Error.Detail);
        }

        [Test]
        public void Resolve_UnavailableById_Fails()
        {
            BackendRegistry.Register(new FakeBackendFactory("ngo", 100, available: false));
            Assert.IsTrue(BackendRegistry.Resolve("ngo").IsFailure);
        }

        [Test]
        public void Register_SameId_Replaces()
        {
            BackendRegistry.Register(new FakeBackendFactory("x", 1));
            var second = new FakeBackendFactory("x", 2);
            BackendRegistry.Register(second);

            Assert.IsTrue(BackendRegistry.TryGet("x", out var factory));
            Assert.AreSame(second, factory);
            Assert.AreEqual(1, BackendRegistry.All.Count);
        }

        [Test]
        public void Register_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => BackendRegistry.Register(null));
        }

        [Test]
        public void Capabilities_SupportsTopology()
        {
            var caps = BackendCapabilities.SharedMode | BackendCapabilities.HostClient;

            Assert.IsTrue(caps.Supports(NetworkTopology.Shared));
            Assert.IsTrue(caps.Supports(NetworkTopology.HostClient));
            Assert.IsFalse(caps.Supports(NetworkTopology.DedicatedServer));
        }
    }
}
