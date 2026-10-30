using UnityEngine;

namespace OneNet
{
    public static class OneNetLog
    {
        private static ILogSink _sink = new UnityLogSink();

        public static LogLevel MinLevel { get; set; } = LogLevel.Info;

        public static bool IsEnabled(LogLevel level) => level != LogLevel.None && level >= MinLevel;

        public static void SetSink(ILogSink sink) => _sink = sink ?? new UnityLogSink();

        public static void ResetToDefaults()
        {
            _sink = new UnityLogSink();
            MinLevel = LogLevel.Info;
        }

        public static void Verbose(string module, string message) => Write(LogLevel.Verbose, module, message);
        public static void Info(string module, string message) => Write(LogLevel.Info, module, message);
        public static void Warning(string module, string message) => Write(LogLevel.Warning, module, message);
        public static void Error(string module, string message) => Write(LogLevel.Error, module, message);

        public static void Error(string module, OneNetError error) => Write(LogLevel.Error, module, error.ToString());

        private static void Write(LogLevel level, string module, string message)
        {
            if (!IsEnabled(level)) return;
            _sink.Write(level, string.IsNullOrEmpty(module) ? "General" : module, message ?? string.Empty);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ResetToDefaults();

        private sealed class UnityLogSink : ILogSink
        {
            public void Write(LogLevel level, string module, string message)
            {
                string text = $"{OneNetInfo.LogPrefix}[{module}] {message}";
                switch (level)
                {
                    case LogLevel.Error: Debug.LogError(text); break;
                    case LogLevel.Warning: Debug.LogWarning(text); break;
                    default: Debug.Log(text); break;
                }
            }
        }
    }
}