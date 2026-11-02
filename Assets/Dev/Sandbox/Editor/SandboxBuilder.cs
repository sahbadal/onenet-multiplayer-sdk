using OneNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SandboxBuilder
{
    private const string Folder = "Assets/_Sandbox";
    private const string Title = "Build Sandbox";

    private static readonly Vector3[] SpawnPositions =
    {
        new Vector3(-3f, 1f, -1f),
        new Vector3(3f, 1f, -1f),
        new Vector3(-3f, 1f, 3f),
        new Vector3(3f, 1f, 3f)
    };

    [MenuItem("Tools/OneNet Dev/Build Sandbox", priority = 1000)]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "Stop Play Mode first.", "OK");
            return;
        }

        var settings = FindSettings();
        if (settings == null)
        {
            EditorUtility.DisplayDialog(Title, "OneNet settings were not found. Open Tools > OneNet > Setup once, then try again.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.IsValidFolder(Folder) &&
            !EditorUtility.DisplayDialog(Title, "This replaces everything in Assets/_Sandbox.", "Replace", "Cancel"))
        {
            return;
        }

        // Leave any open sandbox scene before its folder is deleted.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.DeleteAsset(Folder);
        AssetDatabase.CreateFolder("Assets", "_Sandbox");

        var player = SavePrefab(CreatePlayer(), "SandboxPlayer");
        var box = SavePrefab(CreateBox(), "SandboxBox");
        CreateScene(box);
        AssignSettings(settings, player, box);

        AssetDatabase.SaveAssets();
        Debug.Log("[Sandbox] Ready. Press Play, or use Tools > OneNet > Test With Multiple Players.");
    }

    private static GameObject CreatePlayer()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "SandboxPlayer";
        go.AddComponent<NetworkTransform>();
        go.AddComponent<SandboxMover>();
        go.AddComponent<SandboxHealth>();
        return go;
    }

    private static GameObject CreateBox()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "SandboxBox";
        go.transform.localScale = Vector3.one * 0.5f;
        go.AddComponent<NetworkEntity>();
        go.AddComponent<NetworkTransform>();
        go.AddComponent<SandboxSpinner>();
        return go;
    }

    private static GameObject SavePrefab(GameObject source, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(source, $"{Folder}/{name}.prefab");
        Object.DestroyImmediate(source);
        return prefab;
    }

    private static void CreateScene(GameObject boxPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var camera = Camera.main;
        if (camera != null)
            camera.transform.SetPositionAndRotation(new Vector3(0f, 8f, -9f), Quaternion.Euler(40f, 0f, 0f));

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(2f, 1f, 2f);

        for (int i = 0; i < SpawnPositions.Length; i++)
        {
            var point = new GameObject($"SpawnPoint {i + 1}");
            point.transform.position = SpawnPositions[i];

            var spawn = new SerializedObject(point.AddComponent<SpawnPoint>());
            spawn.FindProperty("order").intValue = i;
            spawn.ApplyModifiedPropertiesWithoutUndo();
        }

        var tester = new SerializedObject(new GameObject("Tester").AddComponent<SandboxTester>());
        tester.FindProperty("boxPrefab").objectReferenceValue = boxPrefab;
        tester.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, $"{Folder}/Sandbox.unity");
    }

    private static void AssignSettings(OneNetSettings settings, GameObject player, GameObject box)
    {
        var serialized = new SerializedObject(settings);
        serialized.FindProperty("player.playerPrefab").objectReferenceValue = player;

        var prefabs = serialized.FindProperty("objects.prefabs");
        for (int i = prefabs.arraySize - 1; i >= 0; i--)
            if (prefabs.GetArrayElementAtIndex(i).objectReferenceValue == null) prefabs.DeleteArrayElementAtIndex(i);

        bool hasBox = false;
        for (int i = 0; i < prefabs.arraySize; i++)
            if (prefabs.GetArrayElementAtIndex(i).objectReferenceValue == box) hasBox = true;

        if (!hasBox)
        {
            prefabs.InsertArrayElementAtIndex(prefabs.arraySize);
            prefabs.GetArrayElementAtIndex(prefabs.arraySize - 1).objectReferenceValue = box;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(settings);
    }

    private static OneNetSettings FindSettings()
    {
        var guids = AssetDatabase.FindAssets("t:" + nameof(OneNetSettings));
        return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<OneNetSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }
}
