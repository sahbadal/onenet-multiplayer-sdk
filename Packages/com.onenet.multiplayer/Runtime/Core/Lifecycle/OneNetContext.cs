namespace OneNet
{
    public sealed class OneNetContext
    {
        public OneNetSettings Settings { get; }
        public ServiceRegistry Services { get; }

        internal OneNetContext(OneNetSettings settings, ServiceRegistry services)
        {
            Settings = settings;
            Services = services;
        }
    }
}
