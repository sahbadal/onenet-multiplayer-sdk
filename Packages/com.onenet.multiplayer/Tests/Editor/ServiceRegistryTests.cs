using System;
using NUnit.Framework;

namespace OneNet.Tests
{
    public class ServiceRegistryTests
    {
        private sealed class Ping { }

        [Test]
        public void Register_ThenGet_ReturnsSameInstance()
        {
            var registry = new ServiceRegistry();
            var ping = new Ping();
            registry.Register(ping);

            Assert.AreSame(ping, registry.Get<Ping>());
            Assert.IsTrue(registry.Contains<Ping>());
        }

        [Test]
        public void Register_Twice_Throws()
        {
            var registry = new ServiceRegistry();
            registry.Register(new Ping());

            Assert.Throws<InvalidOperationException>(() => registry.Register(new Ping()));
        }

        [Test]
        public void Register_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ServiceRegistry().Register<Ping>(null));
        }

        [Test]
        public void TryGet_Missing_ReturnsFalse()
        {
            Assert.IsFalse(new ServiceRegistry().TryGet<Ping>(out var ping));
            Assert.IsNull(ping);
        }
    }
}
