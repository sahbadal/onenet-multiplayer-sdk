using System.Collections.Generic;
using NUnit.Framework;

namespace OneNet.Tests
{
    public class LoggingTests
    {
        private sealed class CaptureSink : ILogSink
        {
            public readonly List<(LogLevel level, string module, string message)> Entries = new();
            public void Write(LogLevel level, string module, string message) => Entries.Add((level, module, message));
        }

        private CaptureSink _sink;

        [SetUp]
        public void SetUp()
        {
            _sink = new CaptureSink();
            OneNetLog.SetSink(_sink);
            OneNetLog.MinLevel = LogLevel.Verbose;
        }

        [TearDown]
        public void TearDown() => OneNetLog.ResetToDefaults();

        [Test]
        public void MessageBelowMinLevel_IsNotWritten()
        {
            OneNetLog.MinLevel = LogLevel.Warning;
            OneNetLog.Info("Test", "hidden");
            OneNetLog.Warning("Test", "shown");

            Assert.AreEqual(1, _sink.Entries.Count);
            Assert.AreEqual("shown", _sink.Entries[0].message);
        }

        [Test]
        public void LevelNone_DisablesEverything()
        {
            OneNetLog.MinLevel = LogLevel.None;
            OneNetLog.Error("Test", "hidden");

            Assert.AreEqual(0, _sink.Entries.Count);
        }

        [Test]
        public void ModuleLog_PassesModuleName()
        {
            var log = new ModuleLog("Session");
            log.Info("hello");

            Assert.AreEqual("Session", _sink.Entries[0].module);
            Assert.AreEqual(LogLevel.Info, _sink.Entries[0].level);
        }

        [Test]
        public void EmptyModule_FallsBackToGeneral()
        {
            OneNetLog.Info(null, "hello");
            Assert.AreEqual("General", _sink.Entries[0].module);
        }

        [Test]
        public void ErrorOverload_WritesCode()
        {
            OneNetLog.Error("Session", OneNetErrors.Session.RoomFull);
            StringAssert.Contains("ON-SESSION-005", _sink.Entries[0].message);
        }
    }
}