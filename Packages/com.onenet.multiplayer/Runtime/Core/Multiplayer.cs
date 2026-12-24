using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    public static class Multiplayer
    {
        private static readonly ModuleLog Log = new ModuleLog("Core");

        private static OneNetRuntime _runtime;
        private static OneNetRunner _runner;

        public static event Action OnReady;
        public static event Action OnShutdown;

        public static bool IsReady => _runtime != null && _runtime.IsRunning;

        public static OneNetSettings Settings =>
            _runtime != null ? _runtime.Settings : OneNetSettings.GetOrDefault();

        public static ISession Session => GetService<ISession>();
        public static ILobby Lobby => GetService<ILobby>();
        public static IEvents Events => GetService<IEvents>();
        public static IPlayers Players => GetService<IPlayers>();
        public static IObjects Objects => GetService<IObjects>();
        public static IVoice Voice => GetService<IVoice>();
        public static IDiagnostics Diagnostics => GetService<IDiagnostics>();

        public static string BackendId => TryGetBackend(out var backend) ? backend.Id : null;

        public static bool Supports(BackendCapabilities capabilities) =>
            TryGetBackend(out var backend) && backend.Capabilities.HasAll(capabilities);

        public static T GetNative<T>() where T : class =>
            TryGetBackend(out var backend) ? backend.Native as T : null;

        public static void Initialize() =>
            Initialize(OneNetSettings.GetOrDefault(), CreateDefaultModules(), Application.isPlaying);

        internal static void Initialize(OneNetSettings settings, IEnumerable<IOneNetModule> modules, bool createRunner)
        {
            if (IsReady) return;

            OneNetLog.MinLevel = settings.General.LogLevel;
            _runtime = new OneNetRuntime(settings, modules);
            _runtime.Start();

            if (createRunner) _runner = OneNetRunner.Create();

            Log.Info($"Ready (v{OneNetInfo.Version})");
            SafeEvents.Invoke(OnReady);
        }

        public static void Shutdown()
        {
            if (!IsReady) return;

            SafeEvents.Invoke(OnShutdown);
            _runtime.Stop();
            _runtime = null;

            if (_runner != null)
            {
                var runner = _runner;
                _runner = null;
                runner.Release();
            }

            Log.Info("Shut down");
        }

        public static void WhenReady(Action action)
        {
            if (action == null) return;
            if (IsReady)
            {
                action();
                return;
            }

            void Handler()
            {
                OnReady -= Handler;
                action();
            }

            OnReady += Handler;
        }

        internal static T GetService<T>() where T : class
        {
            if (!IsReady) throw new InvalidOperationException(OneNetErrors.Core.NotReady.ToString());
            return _runtime.Services.Get<T>();
        }

        internal static bool TryGetService<T>(out T service) where T : class
        {
            service = null;
            return IsReady && _runtime.Services.TryGet(out service);
        }

        internal static bool TryGetBackend(out INetworkBackend backend)
        {
            backend = null;
            return IsReady && _runtime.Services.TryGet(out backend);
        }

        internal static void Tick(float deltaTime) => _runtime?.Tick(deltaTime);

        private static IOneNetModule[] CreateDefaultModules() => new IOneNetModule[]
        {
            new BackendModule(),
            new MessageRouter(),
            new SessionService(),
            new LobbyService(),
            new EventsService(),
            new PlayersService(),
            new ObjectsService(),
            new VoiceService(),
            new SyncService(),
            new NetVarService(),
            new DiagnosticsService()
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _runtime = null;
            _runner = null;
            OnReady = null;
            OnShutdown = null;
        }
    }
}
