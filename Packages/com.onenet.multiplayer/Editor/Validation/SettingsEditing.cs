using System;
using UnityEditor;

namespace OneNet.Editor
{
    internal static class SettingsEditing
    {
        public static void Modify(OneNetSettings settings, string undoName, Action<OneNetSettings> change)
        {
            Undo.RecordObject(settings, undoName);
            change(settings);
            EditorUtility.SetDirty(settings);
            if (EditorUtility.IsPersistent(settings)) AssetDatabase.SaveAssetIfDirty(settings);
        }

        public static void SetBackend(OneNetSettings settings, string backendId) =>
            Modify(settings, "Change OneNet Backend", s => s.general.backendId = backendId);
    }
}
