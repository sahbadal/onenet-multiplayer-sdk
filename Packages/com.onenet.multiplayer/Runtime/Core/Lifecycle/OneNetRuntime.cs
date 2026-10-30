using System;
using System.Collections.Generic;
using System.Linq;

namespace OneNet
{
    internal sealed class OneNetRuntime
    {
        private static readonly ModuleLog Log = new ModuleLog("Runtime");

        private readonly List<IOneNetModule> _pending;
        private readonly List<IOneNetModule> _started = new List<IOneNetModule>();
        private readonly List<IOneNetTickable> _tickables = new List<IOneNetTickable>();

        public OneNetSettings Settings { get; }
        public ServiceRegistry Services { get; } = new ServiceRegistry();
        public bool IsRunning { get; private set; }

        public OneNetRuntime(OneNetSettings settings, IEnumerable<IOneNetModule> modules)
        {
            Settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
            _pending = (modules ?? Enumerable.Empty<IOneNetModule>())
                .Where(module => module != null)
                .OrderBy(module => module.Order)
                .ToList();
        }

        public void Start()
        {
            if (IsRunning) return;

            var context = new OneNetContext(Settings, Services);
            foreach (var module in _pending)
            {
                try
                {
                    module.Initialize(context);
                    _started.Add(module);
                    if (module is IOneNetTickable tickable) _tickables.Add(tickable);
                }
                catch (Exception e)
                {
                    // One broken module must not take the whole SDK down.
                    Log.Error($"Module {module.GetType().Name} failed to initialize: {e}");
                }
            }

            IsRunning = true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRunning) return;

            for (int i = 0; i < _tickables.Count; i++)
            {
                try
                {
                    _tickables[i].Tick(deltaTime);
                }
                catch (Exception e)
                {
                    Log.Error($"{_tickables[i].GetType().Name}.Tick failed: {e}");
                }
            }
        }

        public void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;

            for (int i = _started.Count - 1; i >= 0; i--)
            {
                try
                {
                    _started[i].Shutdown();
                }
                catch (Exception e)
                {
                    Log.Error($"Module {_started[i].GetType().Name} failed to shut down: {e}");
                }
            }

            _started.Clear();
            _tickables.Clear();
            Services.Clear();
        }
    }
}
