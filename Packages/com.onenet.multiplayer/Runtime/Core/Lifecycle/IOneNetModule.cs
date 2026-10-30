namespace OneNet
{
    public interface IOneNetModule
    {
        int Order { get; }
        void Initialize(OneNetContext context);
        void Shutdown();
    }
}
