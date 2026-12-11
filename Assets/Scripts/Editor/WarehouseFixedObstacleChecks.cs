using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Geometry and compatibility checks run in Edit Mode without a trainer or ONNX evaluation.
public static class WarehouseFixedObstacleChecks
{
    static int passed;

    public static void RunBatch()
    {
        try
        {
            Run();
            WarehouseStartupChecks.Run();
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            WarehouseGapClosureTools.Preview();
            var preview = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Camera camera = null;
            GameObject layoutRoot = null;
            foreach (var item in preview.GetRootGameObjects())
            {
                if (item.TryGetComponent<Camera>(out var candidate)) camera = candidate;
                if (item.name == "Gap Closure Preview (layout only)") layoutRoot = item;
            }
            Require(camera != null, "Preview scene contains a top-down camera");
            Require(layoutRoot != null && layoutRoot.GetComponentsInChildren<ShelfUnit>().Length == 12 &&
                layoutRoot.transform.Find("Warehouse/FixedObstacles/Wall_Fixed_01_Shelf4_5_Gap") != null,
                "Preview shows the actual twelve-shelf obstacle layout after scene replacement");
            var target = new RenderTexture(900, 1200, 24);
            var image = new Texture2D(900, 1200, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,900,1200),0,0);
                image.Apply();
                string output = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../results/fixed_obstacle_validation_v1"));
                System.IO.Directory.CreateDirectory(output);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, "preview.png"), image.EncodeToPNG());
                Debug.Log("[FixedObstacleChecks] Preview image: " + output);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
            }
            Debug.Log("PASS: Fixed obstacle batch validation and preview rendering");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    [MenuItem("Warehouse/Checks/Fixed Obstacles")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Run fixed-obstacle checks outside Play Mode.");
        passed = 0;
        GameObject root = null;
        GameObject agentObject = null;
        WarehouseEnvironmentPreset layout = null;
        WarehouseExperimentConfig legacy = null;
        try
        {
            var original = AssetDatabase.LoadAssetAtPath<WarehouseEnvironmentPreset>(
                "Assets/ExperimentConfigs/Experiments/Small_2Gate_12Shelves.asset");
            var blocked = AssetDatabase.LoadAssetAtPath<WarehouseEnvironmentPreset>(WarehouseGapClosureTools.PresetPath);
            Require(original != null && blocked != null, "Both layout assets load");
            Require(WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(original) ==
                "bf26b0a8b023fb396372891d273f21482d32d1131210e9a4ac159bc52d46274f",
                "Existing environment hash matches the recorded ten-seed training runs");
            var catalog = Resources.Load<WarehouseExperimentConfigCatalog>("WarehouseExperimentConfigCatalog");
            var none = catalog.Find("None_gapClosure_v1");
            var st = catalog.Find("STseparated_successRoute_gapClosure_v1");
            Require(none.environmentPreset == blocked && st.environmentPreset == blocked,
                "Both new configs select the same layout in the catalog");
            Require(none.pheromoneMode == WarehousePheromoneMode.None &&
                st.pheromoneMode == WarehousePheromoneMode.SubtaskSeparated, "Expected comparison modes");
            foreach (var field in typeof(WarehouseExperimentConfig).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.Name == "configId" || field.Name == "pheromoneMode") continue;
                Require(Equals(field.GetValue(none), field.GetValue(st)), "Comparison setting agrees: " + field.Name);
            }
            Require(none.agentCount == 16 && none.agentContactStopSeconds == 1f,
                "Agent count and collision stop are unchanged");
            Require(WarehouseExperimentRuntime.GetConfigContentHash(catalog.Find("None_v4")) ==
                "7e26629370466a456b6b5ce25ae968f244d5d08c9eeceed8c2e41d74e726002a",
                "Existing None config hash is unchanged");
            Require(WarehouseExperimentRuntime.GetConfigContentHash(catalog.Find("STseparated_successRoute_v3")) ==
                "19780e488c338195666f9939c62845487a91d3457705f1fda4aa33fc39d33ace",
                "Existing ST config hash is unchanged");

            layout = UnityEngine.Object.Instantiate(original);
            string emptyHash = WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout);
            layout.fixedObstacles = null;
            Require(WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout) == emptyHash,
                "Null and empty arrays preserve old fingerprints");
            UnityEngine.Object.DestroyImmediate(layout);
            layout = UnityEngine.Object.Instantiate(blocked);
            string blockedHash = WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout);
            var obstacle = layout.fixedObstacles[0];
            Action[] mutations = {
                () => obstacle.label += "changed",
                () => obstacle.enabled = false,
                () => obstacle.centerXZ += new Vector2(0.0001f, 0f),
                () => obstacle.centerXZ += new Vector2(0f, 0.0001f),
                () => obstacle.sizeXZ += new Vector2(0.0001f, 0f),
                () => obstacle.sizeXZ += new Vector2(0f, 0.0001f),
                () => obstacle.height += 0.0001f
            };
            foreach (var mutate in mutations)
            {
                string before = WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout);
                mutate();
                Require(before != WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout),
                    "Every obstacle field, including small coordinate changes, affects the hash");
            }
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                string french = WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                Require(french == WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(layout),
                    "Obstacle hashes are independent of decimal separators");
            }
            finally { CultureInfo.CurrentCulture = previousCulture; }
            UnityEngine.Object.DestroyImmediate(layout);
            layout = UnityEngine.Object.Instantiate(blocked);

            root = new GameObject("FixedObstacleChecks");
            root.transform.position = new Vector3(500f, 0f, 500f);
            var generator = root.AddComponent<WarehouseGenerator>();
            generator.ApplyEnvironmentPreset(layout);
            generator.fixedObstacles[0].height = 4f;
            Require(layout.fixedObstacles[0].height == 3f, "Generator makes a deep copy of the layout");
            generator.ApplyEnvironmentPreset(layout);
            generator.Generate();
            Require(generator.GeneratedFixedObstacleCount == 1 && generator.GeneratedShelves.Count == 12 &&
                generator.GateCount == 2, "One obstacle, twelve shelves and two gates are generated");
            var barrier = generator.transform.Find("Warehouse/FixedObstacles/Wall_Fixed_01_Shelf4_5_Gap");
            Require(barrier != null && barrier.GetComponent<BoxCollider>() != null, "Physical barrier has a wall prefix");
            Require((barrier.localPosition - new Vector3(9.4f, 1.5f, 14f)).sqrMagnitude < 0.00001f &&
                (barrier.localScale - new Vector3(1.2f, 3f, 4.04f)).sqrMagnitude < 0.00001f,
                "Barrier fills the intended gap with a small overlap at the shelf ends");
            Physics.SyncTransforms();
            Vector3 start = root.transform.TransformPoint(new Vector3(6.3f, 0.8f, 14f));
            Vector3 end = root.transform.TransformPoint(new Vector3(12.5f, 0.8f, 14f));
            Require(Physics.Linecast(start, end, out var hit) && hit.collider.transform == barrier,
                "The direct crossing hits the generated barrier at sensor height");
            Require(Physics.SphereCast(start, 0.3f, (end-start).normalized, out hit, (end-start).magnitude) &&
                hit.collider.transform == barrier, "SphereCast observations can detect the barrier");
            agentObject = new GameObject("InactiveObstacleSensorCheck");
            agentObject.SetActive(false);
            var agent = agentObject.AddComponent<WarehouseRobotAgent>();
            var sensor = new WarehouseObservations(agent);
            Require((bool)typeof(WarehouseObservations).GetMethod("IsWall", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sensor, new object[] {barrier.name, "Untagged"}), "Observation classifies the barrier as a wall");
            Require((bool)typeof(WarehouseRobotAgent).GetMethod("IsWallObject", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(agent, new object[] {barrier.name}), "Agent contact handling classifies the barrier as a wall");
            CheckConnectivity(generator);

            generator.Generate();
            Require(generator.GeneratedFixedObstacleCount == 1 &&
                generator.transform.Find("Warehouse/FixedObstacles").childCount == 1 && root.transform.childCount == 1,
                "Regeneration replaces the previous warehouse and barrier");
            layout.fixedObstacles[0].enabled = false;
            generator.Generate();
            Require(generator.GeneratedFixedObstacleCount == 0 && generator.transform.Find("Warehouse/FixedObstacles") == null,
                "Disabling the entry reopens the gap");
            generator.ApplyEnvironmentPreset(original);
            generator.Generate();
            Require(generator.GeneratedFixedObstacleCount == 0 && generator.fixedObstacles.Length == 0,
                "Switching to the old layout removes all fixed barriers");
            Physics.SyncTransforms();
            Require(!Physics.Linecast(start, end), "The original gap is physically open again");
            generator.ApplyEnvironmentPreset(blocked);
            legacy = UnityEngine.Object.Instantiate(none);
            legacy.environmentPreset = null;
            WarehouseExperimentRuntime.ApplyGeneratorLayout(generator, legacy);
            Require(generator.fixedObstacles.Length == 0, "Legacy config application clears obstacle settings");
            generator.ApplyEnvironmentPreset(blocked);
            generator.ApplyPreset(WarehousePreset.Tiny);
            Require(generator.fixedObstacles.Length == 0, "Built-in preset application clears obstacle settings");
            generator.environmentPreset = null;
            generator.fixedObstacles = new[] {new WarehouseFixedObstacle {centerXZ = Vector2.one, sizeXZ = Vector2.zero}};
            bool rejected = false;
            try { generator.ValidateFixedObstacles(); } catch (InvalidOperationException) { rejected = true; }
            Require(rejected, "Invalid dimensions are rejected");
            generator.fixedObstacles[0].sizeXZ = Vector2.one;
            generator.fixedObstacles[0].centerXZ = new Vector2(float.NaN, 1f);
            rejected = false;
            try { generator.ValidateFixedObstacles(); } catch (InvalidOperationException) { rejected = true; }
            Require(rejected, "Non-finite positions are rejected");
            Require(WarehouseExperimentRuntime.GetEnvironmentPresetContentHash(blocked) == blockedHash,
                "Tests never mutate the source environment asset");
            Debug.Log($"PASS: Fixed obstacles ({passed} checks)");
        }
        finally
        {
            if (agentObject != null) UnityEngine.Object.DestroyImmediate(agentObject);
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            if (layout != null) UnityEngine.Object.DestroyImmediate(layout);
            if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
        }
    }

    static void CheckConnectivity(WarehouseGenerator generator)
    {
        const float step = 0.25f, clearance = 0.55f;
        int width = Mathf.RoundToInt(generator.warehouseWidth / step) + 1;
        int depth = Mathf.RoundToInt(generator.warehouseDepth / step) + 1;
        var blocked = new bool[width,depth];
        var bounds = new List<Bounds>();
        foreach (var shelf in generator.GeneratedShelves)
            bounds.Add(shelf.GetComponent<BoxCollider>().bounds);
        foreach (var collider in generator.transform.Find("Warehouse/FixedObstacles").GetComponentsInChildren<BoxCollider>())
            bounds.Add(collider.bounds);
        for (int x = 0; x < width; x++) for (int z = 0; z < depth; z++)
        {
            Vector3 point = generator.transform.TransformPoint(new Vector3(x*step,0.8f,z*step));
            blocked[x,z] = x*step < clearance || z*step < clearance ||
                x*step > generator.warehouseWidth-clearance || z*step > generator.warehouseDepth-clearance;
            foreach (var box in bounds)
                if (point.x > box.min.x-clearance && point.x < box.max.x+clearance &&
                    point.z > box.min.z-clearance && point.z < box.max.z+clearance) blocked[x,z] = true;
        }
        var visited = new bool[width,depth];
        var queue = new Queue<Vector2Int>();
        Vector2Int south = new Vector2Int(Mathf.RoundToInt(12.5f/step), Mathf.RoundToInt(1f/step));
        Require(!blocked[south.x,south.y], "South gate approach is open");
        queue.Enqueue(south); visited[south.x,south.y] = true;
        var offsets = new[] {Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var offset in offsets)
            {
                var next = current + offset;
                if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= depth ||
                    blocked[next.x,next.y] || visited[next.x,next.y]) continue;
                visited[next.x,next.y] = true; queue.Enqueue(next);
            }
        }
        Require(visited[Mathf.RoundToInt(12.5f/step),Mathf.RoundToInt(39f/step)], "The north gate remains connected");
        foreach (var shelf in generator.GeneratedShelves)
        {
            Vector3 position = generator.transform.InverseTransformPoint(shelf.transform.position);
            foreach (float x in new[] {position.x-0.8f,position.x+generator.shelfDepth+0.8f})
                Require(visited[Mathf.RoundToInt(x/step),Mathf.RoundToInt((position.z+4f)/step)],
                    "Both access sides remain reachable: " + shelf.shelfID);
        }
    }

    static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
        passed++;
    }
}
