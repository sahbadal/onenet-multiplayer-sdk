using UnityEditor;

namespace OneNet.Editor
{
    internal static class OneNetAboutMenu
    {
        [MenuItem("Tools/OneNet/About", priority = 1000)]
        private static void ShowAbout()
        {
            EditorUtility.DisplayDialog(
                OneNetInfo.DisplayName,
                $"Version {OneNetInfo.Version}\n\nOne API for any multiplayer backend.",
                "OK");
        }
    }
}