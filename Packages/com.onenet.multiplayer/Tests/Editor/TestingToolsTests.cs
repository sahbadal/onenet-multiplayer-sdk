using System.Linq;
using NUnit.Framework;
using OneNet.Editor;
using UnityEditor;
using UnityEngine;

namespace OneNet.Tests
{
    public class TestingToolsTests
    {
        private OneNetSettings _settings;

        [SetUp]
        public void SetUp() => _settings = ScriptableObject.CreateInstance<OneNetSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void BuildPath_UsesPlatformExtension_AndSafeName()
        {
            Assert.AreEqual("Builds/OneNetTest/My_Game.exe",
                MultiplayerTestRunner.BuildPath(BuildTarget.StandaloneWindows64, "My:Game"));
            Assert.AreEqual("Builds/OneNetTest/Game.app",
                MultiplayerTestRunner.BuildPath(BuildTarget.StandaloneOSX, ""));
            Assert.AreEqual("Builds/OneNetTest/Game.x86_64",
                MultiplayerTestRunner.BuildPath(BuildTarget.StandaloneLinux64, "Game"));
        }

        [Test]
        public void IsDesktop_OnlyForStandaloneTargets()
        {
            Assert.IsTrue(MultiplayerTestRunner.IsDesktop(BuildTarget.StandaloneWindows64));
            Assert.IsTrue(MultiplayerTestRunner.IsDesktop(BuildTarget.StandaloneLinux64));
            Assert.IsFalse(MultiplayerTestRunner.IsDesktop(BuildTarget.Android));
            Assert.IsFalse(MultiplayerTestRunner.IsDesktop(BuildTarget.WebGL));
        }

        [TestCase((int)GameProfiles.Profile.Casual, 16, 20)]
        [TestCase((int)GameProfiles.Profile.Competitive, 10, 30)]
        [TestCase((int)GameProfiles.Profile.TurnBased, 8, 5)]
        [TestCase((int)GameProfiles.Profile.LargeWorld, 64, 10)]
        public void Profiles_ApplyValues(int profileIndex, int maxPlayers, int sendRate)
        {
            GameProfiles.Apply(_settings, (GameProfiles.Profile)profileIndex);

            Assert.AreEqual(maxPlayers, _settings.Session.MaxPlayers);
            Assert.AreEqual(sendRate, _settings.Sync.SendRate);
        }

        [TestCase((int)GameProfiles.Profile.Casual)]
        [TestCase((int)GameProfiles.Profile.Competitive)]
        [TestCase((int)GameProfiles.Profile.TurnBased)]
        [TestCase((int)GameProfiles.Profile.LargeWorld)]
        public void Profiles_PassSyncValidation(int profileIndex)
        {
            GameProfiles.Apply(_settings, (GameProfiles.Profile)profileIndex);

            var issues = ValidationRunner.Run(_settings, new IValidationRule[] { new SyncRule() });

            Assert.IsFalse(issues.Any(), string.Join(", ", issues));
        }
    }
}
