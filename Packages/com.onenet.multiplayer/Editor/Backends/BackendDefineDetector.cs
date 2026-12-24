using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace OneNet.Editor
{
    [InitializeOnLoad]
    internal static class BackendDefineDetector
    {
        private static readonly (string Define, string TypeName)[] Backends =
        {
            ("ONENET_FUSION", "Fusion.NetworkRunner, Fusion.Runtime"),
            ("ONENET_PHOTON_VOICE", "Photon.Voice.Fusion.FusionVoiceClient, PhotonVoice.Fusion"),
            ("ONENET_NGO", "Unity.Netcode.NetworkManager, Unity.Netcode.Runtime")
        };

        private static readonly NamedBuildTarget[] Targets =
        {
            NamedBuildTarget.Standalone,
            NamedBuildTarget.Android,
            NamedBuildTarget.iOS,
            NamedBuildTarget.WebGL,
            NamedBuildTarget.Server
        };

        static BackendDefineDetector()
        {
            EditorApplication.delayCall += Refresh;
        }

        [MenuItem("Tools/OneNet/Refresh Backend Detection", priority = 200)]
        internal static void Refresh()
        {
            foreach (var (define, typeName) in Backends)
            {
                bool installed = Type.GetType(typeName) != null;
                foreach (var target in Targets) SetDefine(target, define, installed);
            }
        }

        private static void SetDefine(NamedBuildTarget target, string define, bool enabled)
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbols(target)
                .Split(';')
                .Select(symbol => symbol.Trim())
                .Where(symbol => symbol.Length > 0)
                .ToList();

            if (symbols.Contains(define) == enabled) return;

            if (enabled) symbols.Add(define);
            else symbols.Remove(define);

            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
            OneNetLog.Info("Setup", $"{(enabled ? "Added" : "Removed")} {define} for {target.TargetName}");
        }
    }
}
