using System;
using UnityEngine;

namespace OneNet
{
    public sealed class OneNetSettings : ScriptableObject
    {
        [SerializeField] internal GeneralOptions general = new GeneralOptions();
        [SerializeField] internal SessionOptions session = new SessionOptions();
        [SerializeField] internal PlayerOptions player = new PlayerOptions();
        [SerializeField] internal ObjectOptions objects = new ObjectOptions();
        [SerializeField] internal EventOptions events = new EventOptions();
        [SerializeField] internal SyncOptions sync = new SyncOptions();
        [SerializeField] internal VoiceOptions voice = new VoiceOptions();
        [SerializeField] internal DiagnosticsOptions diagnostics = new DiagnosticsOptions();

        public GeneralOptions General => general;
        public SessionOptions Session => session;
        public PlayerOptions Player => player;
        public ObjectOptions Objects => objects;
        public EventOptions Events => events;
        public SyncOptions Sync => sync;
        public VoiceOptions Voice => voice;
        public DiagnosticsOptions Diagnostics => diagnostics;

        private static OneNetSettings _instance;
        private static OneNetSettings _fallback;
        private static bool _creatingFallback;

        internal static Func<OneNetSettings> EditorLoader;

        public static OneNetSettings Instance
        {
            get
            {
                if (_instance == null && EditorLoader != null) _instance = EditorLoader();
                return _instance;
            }
        }

        public static OneNetSettings GetOrDefault()
        {
            var settings = Instance;
            if (settings != null) return settings;
            if (_fallback != null) return _fallback;

            OneNetLog.Warning("Settings", OneNetErrors.Core.SettingsMissing.ToString());

            _creatingFallback = true;
            try
            {
                _fallback = CreateInstance<OneNetSettings>();
                _fallback.hideFlags = HideFlags.DontSave;
            }
            finally
            {
                _creatingFallback = false;
            }
            return _fallback;
        }

        internal void Sanitize()
        {
            general ??= new GeneralOptions();
            session ??= new SessionOptions();
            player ??= new PlayerOptions();
            objects ??= new ObjectOptions();
            events ??= new EventOptions();
            sync ??= new SyncOptions();
            voice ??= new VoiceOptions();
            diagnostics ??= new DiagnosticsOptions();

            general.Sanitize();
            session.Sanitize();
            objects.Sanitize();
            events.Sanitize();
            sync.Sanitize();
            voice.Sanitize();
            diagnostics.Sanitize();
        }

        private void OnEnable()
        {
            if (_creatingFallback) return;
#if UNITY_EDITOR
            // Only the real project asset becomes the instance, not test or temp copies.
            if (!UnityEditor.AssetDatabase.Contains(this)) return;
#endif
            _instance = this;
        }

        private void OnValidate() => Sanitize();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _fallback = null;
    }
}
