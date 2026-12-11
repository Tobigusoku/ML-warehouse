using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WarehouseGapClosureTools
{
    public const string PresetPath = "Assets/ExperimentConfigs/Experiments/Small_2Gate_12Shelves_GapClosure_v1.asset";

    [MenuItem("Warehouse/Preview/Gap Closure Warehouse")]
    public static void Preview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new System.InvalidOperationException("Stop Play Mode before opening a layout preview.");
        if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(PresetPath)))
            throw new System.InvalidOperationException("Gap closure environment preset is missing.");

        // Unity cannot add a scene while an untitled scene is open. Replace only an
        // empty untitled scene; otherwise let the user save it before adding the preview.
        Scene active = SceneManager.GetActiveScene();
        bool replaceEmpty = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(active.path) && active.rootCount == 0;
        if (!replaceEmpty)
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene existing = SceneManager.GetSceneAt(i);
                if (string.IsNullOrEmpty(existing.path) && !EditorSceneManager.SaveScene(existing)) return;
            }
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
            replaceEmpty ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        // Scene replacement unloads unused assets, including assets held only in a
        // local managed variable. Load after the scene transition, not before it.
        var preset = AssetDatabase.LoadAssetAtPath<WarehouseEnvironmentPreset>(PresetPath);
        if (preset == null) throw new System.InvalidOperationException("Gap closure environment preset could not be loaded.");
        var root = new GameObject("Gap Closure Preview (layout only)");
        SceneManager.MoveGameObjectToScene(root, scene);
        var generator = root.AddComponent<WarehouseGenerator>();
        generator.ApplyEnvironmentPreset(preset);
        generator.Generate();
        if (generator.GeneratedShelves.Count != 12 || generator.GeneratedFixedObstacleCount != 1)
            throw new System.InvalidOperationException("Unexpected gap closure preview geometry.");
        Object.DestroyImmediate(generator); // Preview has no training manager or runtime initialization.
        Vector3 previewOffset = new Vector3(1000f, 0f, 1000f);
        root.transform.position = previewOffset; // Avoid overlapping the open training/test scene.

        var cameraObject = new GameObject("Preview Camera");
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 26f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        camera.transform.position = previewOffset + new Vector3(preset.warehouseWidth * 0.5f, 55f, preset.warehouseDepth * 0.5f);
        camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        var lightObject = new GameObject("Preview Light");
        SceneManager.MoveGameObjectToScene(lightObject, scene);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.transform.rotation = Quaternion.Euler(65f, -25f, 0f);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.LookAt(previewOffset + new Vector3(preset.warehouseWidth * 0.5f, 0f,
                preset.warehouseDepth * 0.5f), Quaternion.Euler(90f, 0f, 0f), 28f, true);
        Debug.Log("[GapClosure] Layout preview only. For learning/testing, select None_gapClosure_v1 or STseparated_successRoute_gapClosure_v1 in the existing experiment scenes.");
    }
}
