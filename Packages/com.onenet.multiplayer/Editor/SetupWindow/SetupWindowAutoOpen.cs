using UnityEditor;
using UnityEngine;

namespace OneNet.Editor
{
    [InitializeOnLoad]
    internal static class SetupWindowAutoOpen
    {
        static SetupWindowAutoOpen()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += OpenOnce;
        }

        private static void OpenOnce()
        {
            // Stored per project, so every new project shows the window once.
            string key = "OneNet.SetupShown." + Application.dataPath.GetHashCode();
            if (EditorPrefs.GetBool(key)) return;

            EditorPrefs.SetBool(key, true);
            OneNetSetupWindow.Open();
        }
    }
}
