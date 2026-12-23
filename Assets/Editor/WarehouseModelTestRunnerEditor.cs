using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Barracuda;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(WarehouseModelTestRunner))]
public sealed class WarehouseModelTestRunnerEditor : Editor
{
    const string ModelsFolder = "Assets/Models";
    const int PageSize = 10;
    readonly HashSet<string> checkedPaths = new HashSet<string>(StringComparer.Ordinal);
    string[] assetPaths;
    string query = "";
    bool finalsOnly = true;
    bool showPicker = true;
    int page;

    void OnEnable() => EditorApplication.projectChanged += InvalidateModelList;

    void OnDisable() => EditorApplication.projectChanged -= InvalidateModelList;

    void InvalidateModelList()
    {
        assetPaths = null;
        Repaint();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        showPicker = EditorGUILayout.Foldout(showPicker, "Find inference models", true);
        if (showPicker)
            DrawPicker();
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    void DrawPicker()
    {
        SerializedProperty models = serializedObject.FindProperty(nameof(WarehouseModelTestRunner.models));
        int assigned = Enumerable.Range(0, models.arraySize)
            .Count(i => models.GetArrayElementAtIndex(i).objectReferenceValue != null);
        EditorGUILayout.LabelField($"Models assigned for Play: {assigned}");
        if (assigned == 0)
            EditorGUILayout.HelpBox("No model is assigned to this runner. Check the models below, then use "
                + "Set Models or Set Models and Play.", MessageType.Warning);

        if (assetPaths == null)
        {
            assetPaths = AssetDatabase.IsValidFolder(ModelsFolder)
                ? AssetDatabase.FindAssets("t:NNModel", new[] { ModelsFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => path.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToArray()
                : Array.Empty<string>();
            checkedPaths.IntersectWith(assetPaths);
        }

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUI.BeginChangeCheck();
            query = EditorGUILayout.TextField("Model name or path", query);
            finalsOnly = EditorGUILayout.ToggleLeft("Final models only", finalsOnly);
            if (EditorGUI.EndChangeCheck())
                page = 0;

            string[] terms = query.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var matches = assetPaths.Where(path => (!finalsOnly || IsTopLevel(path))
                && terms.All(term => path.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            int lastPage = Math.Max(0, (matches.Length - 1) / PageSize);
            page = Mathf.Clamp(page, 0, lastPage);
            EditorGUILayout.LabelField($"{matches.Length} matching models · {checkedPaths.Count} checked");
            foreach (string path in matches.Skip(page * PageSize).Take(PageSize))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (EditorGUILayout.ToggleLeft(new GUIContent(name, path), checkedPaths.Contains(path)))
                    checkedPaths.Add(path);
                else
                    checkedPaths.Remove(path);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(page == 0))
                    if (GUILayout.Button("Previous")) page--;
                GUILayout.Label($"{page + 1} / {lastPage + 1}", EditorStyles.centeredGreyMiniLabel);
                using (new EditorGUI.DisabledScope(page == lastPage))
                    if (GUILayout.Button("Next")) page++;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(matches.Length == 0 || terms.Length == 0))
                    if (GUILayout.Button("Check all matches")) checkedPaths.UnionWith(matches);
                using (new EditorGUI.DisabledScope(checkedPaths.Count == 0))
                    if (GUILayout.Button("Clear checks")) checkedPaths.Clear();
            }

            using (new EditorGUI.DisabledScope(checkedPaths.Count == 0))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Set Models"))
                    SetModels();
                bool canRunOnPlay = serializedObject.FindProperty(nameof(WarehouseModelTestRunner.isTestMode)).boolValue
                    && serializedObject.FindProperty(nameof(WarehouseModelTestRunner.runOnPlay)).boolValue;
                using (new EditorGUI.DisabledScope(!canRunOnPlay))
                {
                    if (GUILayout.Button(new GUIContent("Set Models and Play", "Requires Is Test Mode and Run On Play."))
                        && SetModels())
                    {
                        serializedObject.ApplyModifiedProperties();
                        EditorApplication.delayCall += EditorApplication.EnterPlaymode;
                    }
                }
            }
        }
        EditorGUILayout.HelpBox("Use models from one training Config per test batch. The standard runner uses run IDs; "
            + "use the Learning Curve Test Runner for checkpoint evaluation.", MessageType.Info);
    }

    static bool IsTopLevel(string path) => path.LastIndexOf('/') == ModelsFolder.Length;

    bool SetModels()
    {
        var models = checkedPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(AssetDatabase.LoadAssetAtPath<NNModel>).ToArray();
        if (models.Any(model => model == null))
        {
            EditorUtility.DisplayDialog("Model could not be loaded",
                "Refresh the Inspector and check that all selected ONNX assets are imported.", "OK");
            return false;
        }
        SerializedProperty list = serializedObject.FindProperty(nameof(WarehouseModelTestRunner.models));
        list.arraySize = models.Length;
        for (int i = 0; i < models.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
        return true;
    }
}
