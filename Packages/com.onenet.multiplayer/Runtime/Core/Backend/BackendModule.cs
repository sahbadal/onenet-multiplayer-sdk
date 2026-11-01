using System;

namespace OneNet
{
    internal sealed class BackendModule : IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -1000;

        private static readonly ModuleLog Log = new ModuleLog("Backend");

        private INetworkBackend _backend;

        public int Order => ModuleOrder;

        public void Initialize(OneNetContext context)
        {
            var resolved = BackendRegistry.Resolve(context.Settings.General.BackendId);
            if (resolved.IsFailure)
            {
                Log.Warning(resolved.Error.ToString());
                return;
            }

            var factory = resolved.Value;
            _backend = factory.Create();
            if (_backend == null)
            {
                Log.Error(OneNetErrors.Core.NoBackend.With($"Factory '{factory.Id}' returned null."));
                return;
            }

            if (DiagnosticsOptions.IsDevelopment)
            {
                // Always wrapped in development so simulation can be switched on at runtime from the overlay.
                var simulation = new NetworkSimulation(context.Settings.Diagnostics);
                _backend = new SimulatedBackend(_backend, simulation, Environment.TickCount);
                context.Services.Register(simulation);

                if (simulation.Enabled)
                {
                    Log.Warning($"Network simulation is ON: {simulation.LatencyMs} ms ±{simulation.JitterMs} ms, " +
                                $"{simulation.PacketLossPercent:0.#}% loss.");
                }
            }

            context.Services.Register(_backend);
            Log.Info($"Using backend: {factory.DisplayName}");
        }

        public void Tick(float deltaTime) => _backend?.Poll(deltaTime);

        public void Shutdown()
        {
            if (_backend == null) return;

            var backend = _backend;
            _backend = null;
            backend.Dispose();
        }
    }
}
