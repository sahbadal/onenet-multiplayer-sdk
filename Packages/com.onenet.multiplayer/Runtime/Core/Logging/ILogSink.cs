namespace OneNet
{
    public interface ILogSink
    {
        void Write(LogLevel level, string module, string message);
    }
}