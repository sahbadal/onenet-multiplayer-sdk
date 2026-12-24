#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OneNet.UI
{
    internal static class OneNetUIMenu
    {
        [MenuItem("Tools/OneNet/Add Multiplayer UI", priority = 3)]
        [MenuItem("GameObject/OneNet/Multiplayer UI", priority = 10)]
        private static void Add()
        {
            var existing = Object.FindAnyObjectByType<OneNetUI>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            var go = new GameObject("OneNet UI", typeof(OneNetUI));
            Undo.RegisterCreatedObjectUndo(go, "Add OneNet Multiplayer UI");
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
    }
}
#endif
