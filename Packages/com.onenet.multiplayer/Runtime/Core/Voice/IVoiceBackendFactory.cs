using System;

namespace OneNet
{
    public interface IVoiceBackendFactory
    {
        string Id { get; }
        string DisplayName { get; }
        int Priority { get; }
        bool IsAvailable { get; }

        IVoiceBackend Create();
    }

    // Marks an IVoiceBackendFactory for auto-discovery. Also add [UnityEngine.Scripting.Preserve] so IL2CPP keeps it.
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class OneNetVoiceBackendAttribute : Attribute
    {
    }
}
