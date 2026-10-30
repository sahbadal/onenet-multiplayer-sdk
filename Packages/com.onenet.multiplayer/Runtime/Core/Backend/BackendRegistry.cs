using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OneNet
{
    public static class BackendRegistry
    {
        private static readonly ModuleLog Log = new ModuleLog("Backend");
        private static readonly Dictionary<string, IBackendFactory> Factories =
            new Dictionary<string, IBackendFactory>(StringComparer.OrdinalIgnoreCase);

        private static bool _discovered;

        public static IReadOnlyCollection<IBackendFactory> All
        {
            get
            {
                EnsureDiscovered();
                return Factories.Values;
            }
        }

        public static void Register(IBackendFactory factory)
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            if (string.IsNullOrWhiteSpace(factory.Id)) throw new ArgumentException("Backend id is empty.", nameof(factory));
            Factories[factory.Id] = factory;
        }

        public static bool TryGet(string backendId, out IBackendFactory factory)
        {
            EnsureDiscovered();
            factory = null;
            return !string.IsNullOrEmpty(backendId) && Factories.TryGetValue(backendId, out factory);
        }

        public static Result<IBackendFactory> Resolve(string backendId)
        {
            EnsureDiscovered();

            if (IsAuto(backendId))
            {
                var best = Factories.Values
                    .Where(factory => factory.IsAvailable)
                    .OrderByDescending(factory => factory.Priority)
                    .ThenBy(factory => factory.Id, StringComparer.Ordinal)
                    .FirstOrDefault();

                if (best == null) return OneNetErrors.Core.NoBackend;
                return Result<IBackendFactory>.Ok(best);
            }

            if (!Factories.TryGetValue(backendId, out var selected))
                return OneNetErrors.Core.NoBackend.With($"Backend '{backendId}' is not installed.");

            if (!selected.IsAvailable)
                return OneNetErrors.Core.NoBackend.With($"Backend '{backendId}' is installed but not available.");

            return Result<IBackendFactory>.Ok(selected);
        }

        internal static void ResetForTests()
        {
            Factories.Clear();
            _discovered = true;
        }

        internal static void Rediscover()
        {
            Factories.Clear();
            _discovered = false;
        }

        private static bool IsAuto(string backendId) =>
            string.IsNullOrWhiteSpace(backendId) ||
            string.Equals(backendId, GeneralOptions.AutoBackend, StringComparison.OrdinalIgnoreCase);

        private static void EnsureDiscovered()
        {
            if (_discovered) return;
            _discovered = true;

            var coreAssembly = typeof(IBackendFactory).Assembly;
            string coreName = coreAssembly.GetName().Name;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic) continue;
                if (assembly != coreAssembly && !References(assembly, coreName)) continue;

                foreach (var type in SafeGetTypes(assembly))
                {
                    if (type.IsAbstract || !typeof(IBackendFactory).IsAssignableFrom(type)) continue;
                    if (type.GetCustomAttribute<OneNetBackendAttribute>() == null) continue;
                    if (type.GetConstructor(Type.EmptyTypes) == null) continue;

                    try
                    {
                        Register((IBackendFactory)Activator.CreateInstance(type));
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Could not create backend factory {type.FullName}: {e}");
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
