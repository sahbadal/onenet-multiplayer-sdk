using NUnit.Framework;
using UnityEngine;

namespace OneNet.Tests
{
    public class SettingsTests
    {
        private OneNetSettings _settings;

        [SetUp]
        public void SetUp() => _settings = ScriptableObject.CreateInstance<OneNetSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void Defaults_AreSensible()
        {
            Assert.AreEqual(LogLevel.Info, _settings.General.LogLevel);
            Assert.AreEqual(GeneralOptions.AutoBackend, _settings.General.BackendId);
            Assert.AreEqual(NetworkTopology.Shared, _settings.Session.Topology);
            Assert.AreEqual(8, _settings.Session.MaxPlayers);
            Assert.AreEqual(SessionOptions.AutoRegion, _settings.Session.Region);
            Assert.IsTrue(_settings.Player.AutoSpawn);
            Assert.IsFalse(_settings.Voice.Enabled);
        }

        [Test]
        public void Sanitize_FixesInvalidValues()
        {
            _settings.general.backendId = "";
            _settings.session.maxPlayers = 0;
            _settings.session.region = " ";
            _settings.session.connectTimeoutSeconds = 0f;
            _settings.session.reconnectAttempts = 99;
            _settings.events.maxPayloadBytes = 1;
            _settings.events.maxEventsPerSecond = 0;

            _settings.Sanitize();

            Assert.AreEqual(GeneralOptions.AutoBackend, _settings.General.BackendId);
            Assert.AreEqual(1, _settings.Session.MaxPlayers);
            Assert.AreEqual(SessionOptions.AutoRegion, _settings.Session.Region);
            Assert.AreEqual(1f, _settings.Session.ConnectTimeoutSeconds);
            Assert.AreEqual(SessionOptions.MaxReconnectAttempts, _settings.Session.ReconnectAttempts);
            Assert.AreEqual(EventOptions.MinPayloadBytes, _settings.Events.MaxPayloadBytes);
            Assert.AreEqual(1, _settings.Events.MaxEventsPerSecond);
        }

        [Test]
        public void Sanitize_RestoresNullSections()
        {
            _settings.session = null;
            _settings.Sanitize();
            Assert.IsNotNull(_settings.Session);
        }

        [Test]
        public void TempInstance_DoesNotBecomeProjectInstance()
        {
            Assert.AreNotSame(_settings, OneNetSettings.Instance);
        }

        [Test]
        public void GetOrDefault_NeverReturnsNull()
        {
            Assert.IsNotNull(OneNetSettings.GetOrDefault());
        }
    }
}
