using System;

namespace OneNet
{
    public interface IVoiceBackendFactory
    {
        string Id { get; }
        string DisplayName { get; }
        int Priority { get; }
        bool IsAvailable { get; }

        // Whether this voice backend works with the given network backend id (for example "fusion").
        bool Supports(string networkBackendId);

        IVoiceBackend Create();
    }

    // Marks an IVoiceBackendFactory for auto-discovery. Also add [UnityEngine.Scripting.Preserve] so IL2CPP keeps it.
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class OneNetVoiceBackendAttribute : Attribute
    {
    }
}
