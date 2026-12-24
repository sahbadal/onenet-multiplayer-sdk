using System.Linq;
using System.Threading;
using NUnit.Framework;
using OneNet.Editor;
using OneNet.Transport.Local;
using UnityEngine;

namespace OneNet.Tests
{
    public class PolishTests
    {
        private OneNetSettings _settings;

        [SetUp]
        public void SetUp() => _settings = ScriptableObject.CreateInstance<OneNetSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void RegionRule_AutoWithOnlineBackend_GivesTip()
        {
            var issues = ValidationRunner.Run(_settings, new IValidationRule[] { new RegionRule(() => true) });

            Assert.AreEqual("ON-SETUP-801", issues.Single().Code);
            Assert.AreEqual(ValidationSeverity.Info, issues.Single().Severity);
        }

        [Test]
        public void RegionRule_FixedRegion_NoTip()
        {
            _settings.session.region = "in";

            Assert.IsEmpty(ValidationRunner.Run(_settings, new IValidationRule[] { new RegionRule(() => true) }));
        }

        [Test]
        public void RegionRule_OfflineOnly_NoTip()
        {
            Assert.IsEmpty(ValidationRunner.Run(_settings, new IValidationRule[] { new RegionRule(() => false) }));
        }

        [Test]
        public void ServerPing_UnknownForBackendWithoutProvider()
        {
            var services = new ServiceRegistry();
            var backend = new LocalBackend(new LocalHub());
            services.Register<INetworkBackend>(backend);

            var diagnostics = new DiagnosticsService();
            diagnostics.Initialize(new OneNetContext(_settings, services));

            Assert.AreEqual(-1, diagnostics.ServerPing);

            diagnostics.Shutdown();
            backend.Dispose();
        }
    }
}
