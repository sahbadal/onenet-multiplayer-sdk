using UnityEditor;
using UnityEngine;

namespace OneNet.Editor
{
    [InitializeOnLoad]
    internal static class OneNetSettingsAsset
    {
        internal const string Folder = "Assets/OneNet";
        internal const string AssetPath = Folder + "/OneNetSettings.asset";

        static OneNetSettingsAsset()
        {
            OneNetSettings.EditorLoader = Load;
            // Creating assets during domain reload/import is unsafe; wait one editor tick.
            EditorApplication.delayCall += OnEditorReady;
        }

        internal static OneNetSettings Load()
        {
            var settings = AssetDatabase.LoadAssetAtPath<OneNetSettings>(AssetPath);
            if (settings != null) return settings;

            var guids = AssetDatabase.FindAssets("t:" + nameof(OneNetSettings));
            return guids.Length == 0
                ? null
                : AssetDatabase.LoadAssetAtPath<OneNetSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        internal static OneNetSettings GetOrCreate()
        {
            var settings = Load();
            if (settings != null) return settings;

            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", "OneNet");

            settings = ScriptableObject.CreateInstance<OneNetSettings>();
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            OneNetLog.Info("Settings", $"Created {AssetPath}");
            return settings;
        }

        private static void OnEditorReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            GetOrCreate();
            OneNetBuildPreloader.RemoveSettings();
        }
    }
}
