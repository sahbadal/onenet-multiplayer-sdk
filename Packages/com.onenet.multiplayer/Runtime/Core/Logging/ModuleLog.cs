namespace OneNet
{
    public readonly struct ModuleLog
    {
        public string Module { get; }

        public ModuleLog(string module) => Module = string.IsNullOrEmpty(module) ? "General" : module;

        public bool IsEnabled(LogLevel level) => OneNetLog.IsEnabled(level);

        public void Verbose(string message) => OneNetLog.Verbose(Module, message);
        public void Info(string message) => OneNetLog.Info(Module, message);
        public void Warning(string message) => OneNetLog.Warning(Module, message);
        public void Error(string message) => OneNetLog.Error(Module, message);
        public void Error(OneNetError error) => OneNetLog.Error(Module, error);
    }
}