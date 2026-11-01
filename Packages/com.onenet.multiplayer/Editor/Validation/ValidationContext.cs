namespace OneNet.Editor
{
    public sealed class ValidationContext
    {
        public ValidationContext(OneNetSettings settings)
        {
            Settings = settings;
        }

        public OneNetSettings Settings { get; }
    }
}
