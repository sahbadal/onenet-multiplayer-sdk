using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Editor
{
    internal static class PrefabEditing
    {
        public static void AddComponent<T>(GameObject prefab) where T : Component =>
            Edit(prefab, root =>
            {
                if (root.GetComponent<T>() == null) root.AddComponent<T>();
            });

        public static void RemoveComponent<T>(GameObject prefab) where T : Component =>
            Edit(prefab, root =>
            {
                var component = root.GetComponent<T>();
                if (component != null) Object.DestroyImmediate(component);
            });

        private static void Edit(GameObject prefab, Action<GameObject> change)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException($"'{prefab.name}' is not a prefab asset.");

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                change(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
