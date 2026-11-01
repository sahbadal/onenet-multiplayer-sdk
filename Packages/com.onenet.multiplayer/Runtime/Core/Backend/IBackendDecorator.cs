namespace OneNet
{
    // Implemented by wrappers (like network simulation) so optional backend features stay reachable.
    public interface IBackendDecorator
    {
        INetworkBackend Inner { get; }
    }

    public static class BackendExtensions
    {
        public static T Find<T>(this INetworkBackend backend) where T : class
        {
            for (var current = backend; current != null; current = (current as IBackendDecorator)?.Inner)
                if (current is T match) return match;
            return null;
        }
    }
}
