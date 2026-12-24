using System;
using OneNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class QuickStartBuilder
{
    private const string Folder = "Assets/OneNetQuickStart";
    private const string Title = "OneNet Quick Start";

    private static readonly Vector3[] SpawnPositions =
    {
        new Vector3(-3f, 1f, -1f),
        new Vector3(3f, 1f, -1f),
        new Vector3(-3f, 1f, 3f),
        new Vector3(3f, 1f, 3f)
    };

    [MenuItem("Tools/OneNet/Samples/Build Quick Start Scene")]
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
            !EditorUtility.DisplayDialog(Title, $"This replaces everything in {Folder}.", "Replace", "Cancel"))
        {
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.DeleteAsset(Folder);
        AssetDatabase.CreateFolder("Assets", "OneNetQuickStart");

        var source = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        source.name = "QuickStartPlayer";
        source.AddComponent<NetworkTransform>();
        source.AddComponent<QuickStartPlayer>();
        var player = PrefabUtility.SaveAsPrefabAsset(source, $"{Folder}/QuickStartPlayer.prefab");
        Object.DestroyImmediate(source);

        CreateScene();

        var serialized = new SerializedObject(settings);
        serialized.FindProperty("player.playerPrefab").objectReferenceValue = player;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(settings);

        AssetDatabase.SaveAssets();
        Debug.Log("[OneNet] Quick Start scene ready. Press Play, or use Tools > OneNet > Test With Multiple Players.");
    }

    private static void CreateScene()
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

        // Found by name so the sample still compiles when Unity UI is not installed.
        var uiType = Type.GetType("OneNet.UI.OneNetUI, OneNet.UI");
        if (uiType != null) new GameObject("OneNet UI").AddComponent(uiType);
        else Debug.LogWarning("[OneNet] Unity UI (uGUI) is not installed, so the Multiplayer UI was not added.");

        EditorSceneManager.SaveScene(scene, $"{Folder}/QuickStart.unity");
    }

    private static OneNetSettings FindSettings()
    {
        var guids = AssetDatabase.FindAssets("t:" + nameof(OneNetSettings));
        return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<OneNetSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }
}
