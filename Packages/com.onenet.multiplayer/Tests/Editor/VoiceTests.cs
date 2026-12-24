using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OneNet.Editor;
using OneNet.Transport.Local;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class VoiceTests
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
            public readonly PlayersService Players = new PlayersService();
            public readonly FakeVoiceBackend VoiceBackend = new FakeVoiceBackend();
            public readonly VoiceService Voice;
            public readonly List<string> Log = new List<string>();

            public Client(LocalHub hub, OneNetSettings settings)
            {
                Backend = new LocalBackend(hub);
                Voice = new VoiceService(() => VoiceBackend);

                var services = new ServiceRegistry();
                services.Register<INetworkBackend>(Backend);
                var context = new OneNetContext(settings, services);
                Router.Initialize(context);
                Session.Initialize(context);
                Players.Initialize(context);
                Voice.Initialize(context);

                Voice.ConnectionChanged += connected => Log.Add("connected:" + connected);
                Voice.SpeakingChanged += (id, talking) => Log.Add($"speaking:{id}:{talking}");
            }

            public void Join()
            {
                var task = Session.JoinOrCreateAsync("room");
                Assert.IsTrue(task.IsCompleted && task.Result.IsSuccess);
            }

            public void Dispose()
            {
                Voice.Shutdown();
                Players.Shutdown();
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
            _settings.voice.enabled = true;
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

        private void PollAll()
        {
            for (int i = 0; i < 2; i++)
                foreach (var client in _clients) client.Backend.Poll(0f);
        }

        [Test]
        public void Join_AutoConnectsVoice_WithSessionDetails()
        {
            var a = NewClient();
            a.Join();

            Assert.IsTrue(a.Voice.IsConnected);
            Assert.AreEqual("room", a.VoiceBackend.LastArgs.RoomName);
            Assert.AreEqual(1, a.VoiceBackend.LastArgs.LocalPlayerId);
            CollectionAssert.Contains(a.Log, "connected:True");
        }

        [Test]
        public void AutoConnectOff_WaitsForConnectAsync()
        {
            _settings.voice.autoConnect = false;
            var a = NewClient();
            a.Join();
            Assert.IsFalse(a.Voice.IsConnected);

            Assert.IsTrue(a.Voice.ConnectAsync().Result.IsSuccess);
            Assert.IsTrue(a.Voice.IsConnected);
        }

        [Test]
        public void VoiceDisabled_IsNotAvailable()
        {
            _settings.voice.enabled = false;
            var a = NewClient();
            a.Join();

            Assert.IsFalse(a.Voice.IsAvailable);
            Assert.AreEqual(OneNetErrors.Voice.NotAvailable, a.Voice.ConnectAsync().Result.Error);
        }

        [Test]
        public void ConnectBeforeJoin_FailsNotInSession()
        {
            var a = NewClient();
            Assert.AreEqual(OneNetErrors.Session.NotInSession, a.Voice.ConnectAsync().Result.Error);
        }

        [Test]
        public void Transmit_FollowsMuteAndMode()
        {
            var a = NewClient();
            a.Join();
            var backend = a.VoiceBackend;

            Assert.IsTrue(backend.Transmit);
            Assert.IsTrue(backend.VoiceDetection);

            a.Voice.IsMuted = true;
            Assert.IsFalse(backend.Transmit);
            a.Voice.IsMuted = false;

            a.Voice.Mode = VoiceMode.PushToTalk;
            Assert.IsFalse(backend.Transmit);
            Assert.IsFalse(backend.VoiceDetection);

            a.Voice.PushToTalk = true;
            Assert.IsTrue(backend.Transmit);

            a.Voice.IsMuted = true;
            Assert.IsFalse(backend.Transmit);
        }

        [Test]
        public void MuteOnStart_StartsMuted()
        {
            _settings.voice.muteOnStart = true;
            var a = NewClient();
            a.Join();

            Assert.IsTrue(a.Voice.IsMuted);
            Assert.IsFalse(a.VoiceBackend.Transmit);
        }

        [Test]
        public void SpeakingChanged_FiresOnEdgesOnly()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            a.Log.Clear();

            a.VoiceBackend.TalkingPlayers.Add(2);
            a.Voice.Tick(0f);
            a.Voice.Tick(0f);

            Assert.IsTrue(a.Voice.IsSpeaking(2));
            Assert.AreEqual(1, a.Log.Count(entry => entry == "speaking:2:True"));

            a.VoiceBackend.TalkingPlayers.Clear();
            a.Voice.Tick(0f);

            Assert.IsFalse(a.Voice.IsSpeaking(2));
            CollectionAssert.Contains(a.Log, "speaking:2:False");
        }

        [Test]
        public void LocalSpeaking_ReflectsTransmit()
        {
            var a = NewClient();
            a.Join();
            a.Voice.Tick(0f);
            Assert.IsTrue(a.Voice.IsSpeaking(1));

            a.Voice.IsMuted = true;
            a.Voice.Tick(0f);
            Assert.IsFalse(a.Voice.IsSpeaking(1));
        }

        [Test]
        public void Volume_IsClamped_AndReappliedOnConnect()
        {
            _settings.voice.autoConnect = false;
            var a = NewClient();
            a.Voice.SetVolume(2, 3f);
            Assert.AreEqual(1f, a.Voice.GetVolume(2));

            a.Voice.SetVolume(2, 0.25f);
            a.Join();
            a.Voice.ConnectAsync().Wait();

            Assert.AreEqual(0.25f, a.VoiceBackend.Volumes[2]);
        }

        [Test]
        public void LeavingSession_DisconnectsVoice()
        {
            var a = NewClient();
            a.Join();

            Assert.IsTrue(a.Session.LeaveAsync().IsCompleted);

            Assert.IsFalse(a.Voice.IsConnected);
            CollectionAssert.Contains(a.Log, "connected:False");
        }

        [Test]
        public void BackendDrop_ClearsSpeaking()
        {
            var a = NewClient();
            var b = NewClient();
            a.Join();
            b.Join();
            PollAll();
            a.VoiceBackend.TalkingPlayers.Add(2);
            a.Voice.Tick(0f);

            a.VoiceBackend.SimulateDrop();

            Assert.IsFalse(a.Voice.IsSpeaking(2));
            CollectionAssert.Contains(a.Log, "connected:False");
        }

        [Test]
        public void VoiceRule_WarnsWithoutBackend_AndFixTurnsVoiceOff()
        {
            var issues = ValidationRunner.Run(_settings, new IValidationRule[] { new VoiceRule(() => false) });
            Assert.AreEqual("ON-SETUP-901", issues.Single().Code);

            issues.Single().Fix();
            Assert.IsFalse(_settings.Voice.Enabled);
            Assert.IsEmpty(ValidationRunner.Run(_settings, new IValidationRule[] { new VoiceRule(() => false) }));
        }
    }
}
