using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace OneNet.Editor
{
    // Settings join Preloaded Assets only while building, so ProjectSettings stays stable in git.
    internal sealed class OneNetBuildPreloader : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var assets = PlayerSettings.GetPreloadedAssets()
                .Where(asset => asset != null && !(asset is OneNetSettings))
                .ToList();

            assets.Add(OneNetSettingsAsset.GetOrCreate());
            PlayerSettings.SetPreloadedAssets(assets.ToArray());
        }

        public void OnPostprocessBuild(BuildReport report) => RemoveSettings();

        // Also runs when the editor loads, which cleans up after a failed build.
        internal static void RemoveSettings()
        {
            var current = PlayerSettings.GetPreloadedAssets();
            var cleaned = current
                .Where(asset => asset != null && !(asset is OneNetSettings))
                .ToArray();

            if (cleaned.Length == current.Length) return;

            PlayerSettings.SetPreloadedAssets(cleaned);
            AssetDatabase.SaveAssets();
        }
    }
}
