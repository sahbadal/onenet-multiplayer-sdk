using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OneNet
{
    public static class VoiceBackendRegistry
    {
        private static readonly ModuleLog Log = new ModuleLog("Voice");
        private static readonly Dictionary<string, IVoiceBackendFactory> Factories =
            new Dictionary<string, IVoiceBackendFactory>(StringComparer.OrdinalIgnoreCase);

        private static bool _discovered;

        public static IReadOnlyCollection<IVoiceBackendFactory> All
        {
            get
            {
                EnsureDiscovered();
                return Factories.Values;
            }
        }

        public static bool HasAvailable => All.Any(factory => factory.IsAvailable);

        public static void Register(IVoiceBackendFactory factory)
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            Factories[factory.Id] = factory;
        }

        public static IVoiceBackendFactory ResolveBest(string networkBackendId = null)
        {
            EnsureDiscovered();
            return Factories.Values
                .Where(factory => factory.IsAvailable)
                .Where(factory => networkBackendId == null || factory.Supports(networkBackendId))
                .OrderByDescending(factory => factory.Priority)
                .ThenBy(factory => factory.Id, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        internal static void Rediscover()
        {
            Factories.Clear();
            _discovered = false;
        }

        private static void EnsureDiscovered()
        {
            if (_discovered) return;
            _discovered = true;

            var coreAssembly = typeof(IVoiceBackendFactory).Assembly;
            string coreName = coreAssembly.GetName().Name;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly == coreAssembly || !References(assembly, coreName)) continue;

                foreach (var type in SafeGetTypes(assembly))
                {
                    if (type.IsAbstract || !typeof(IVoiceBackendFactory).IsAssignableFrom(type)) continue;
                    if (type.GetCustomAttribute<OneNetVoiceBackendAttribute>() == null) continue;
                    if (type.GetConstructor(Type.EmptyTypes) == null) continue;

                    try
                    {
                        Register((IVoiceBackendFactory)Activator.CreateInstance(type));
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Could not create voice backend factory {type.FullName}: {e}");
                    }
                }
            }
        }

        private static bool References(Assembly assembly, string assemblyName)
        {
            try
            {
                return assembly.GetReferencedAssemblies().Any(reference => reference.Name == assemblyName);
            }
            catch
            {
                return false;
            }
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(type => type != null);
            }
        }
    }
}
