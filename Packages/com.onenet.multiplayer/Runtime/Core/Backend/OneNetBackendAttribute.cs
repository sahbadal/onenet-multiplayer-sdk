using System;

namespace OneNet
{
    // Marks an IBackendFactory for auto-discovery. Also add [UnityEngine.Scripting.Preserve] so IL2CPP keeps it.
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class OneNetBackendAttribute : Attribute
    {
    }
}
