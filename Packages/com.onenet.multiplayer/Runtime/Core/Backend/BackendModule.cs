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

            var diagnostics = context.Settings.Diagnostics;
            if (diagnostics.Simulate && DiagnosticsOptions.IsDevelopment)
            {
                _backend = new SimulatedBackend(_backend, diagnostics, Environment.TickCount);
                Log.Warning($"Network simulation is ON: {diagnostics.LatencyMs} ms ±{diagnostics.JitterMs} ms, " +
                            $"{diagnostics.PacketLossPercent:0.#}% loss.");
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
