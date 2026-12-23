using System;
using System.IO;
using System.Linq;
using Unity.Barracuda;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WarehouseRouteCoverageJob
{
    const string Active = "RouteCoverageJob.Active";
    const string Smoke = "RouteCoverageJob.Smoke";
    const string Group = "RouteCoverageJob.Group";
    static string JobRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
    static bool IsSmoke => SessionState.GetBool(Smoke, false);
    static string Output => IsSmoke ? Path.Combine(JobRoot, "smoke") : JobRoot;
    static int Trials => IsSmoke ? 1 : 3;
    static int Seconds => IsSmoke ? 30 : 300;

    [Serializable]
    class Model
    {
        public string config;
        public string model;
    }

    [Serializable]
    class Plan
    {
        public Model[] models;
    }

    static Model[][] Groups => JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(JobRoot, "plan.json")))
        .models.GroupBy(model => model.config)
        .Select(group => IsSmoke ? group.Take(1).ToArray() : group.ToArray()).ToArray();

    static WarehouseRouteCoverageJob()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false))
                EditorApplication.delayCall += FinishGroup;
        };
    }

    public static void Run() => Start(false);
    public static void RunSmoke() => Start(true);

    static void Start(bool smoke)
    {
        SessionState.SetBool(Active, true);
        SessionState.SetBool(Smoke, smoke);
        SessionState.SetInt(Group, 0);
        EditorApplication.delayCall += StartGroup;
    }

    static void StartGroup()
    {
        try
        {
            Model[] models = Groups[SessionState.GetInt(Group, 0)];
            var pending = models.Where(model => !IsComplete(model)).ToArray();
            if (pending.Length == 0)
            {
                FinishGroup();
                return;
            }

            EditorSceneManager.OpenScene("Assets/Scenes/ml test.unity");
            var runner = UnityEngine.Object.FindObjectsOfType<WarehouseModelTestRunner>().Single();
            runner.models = pending.Select(model =>
                AssetDatabase.LoadAssetAtPath<NNModel>($"Assets/Models/{model.model}.onnx")
                    ?? throw new IOException($"Could not import {model.model}.onnx")).ToArray();
            runner.configSource = WarehouseTestConfigSource.AutoFromTrainingRecord;
            runner.failOnConfigFingerprintMismatch = true;
            runner.resultsFolder = Output;
            runner.testBatchId = "completed_route_coverage_v1";
            runner.isTestMode = true;
            runner.runOnPlay = true;
            runner.stopPlayModeWhenFinished = true;
            runner.trialsPerModel = Trials;
            runner.stopCondition = WarehouseTestStopCondition.FixedDuration;
            runner.durationSecondsPerTrial = Seconds;
            runner.safetyTimeoutSecondsPerTrial = Seconds * 3;
            runner.reseedEachTrial = true;
            runner.baseTrialSeed = 1;
            runner.deterministicInference = true;
            runner.maskPheromoneObservations = false;
            runner.skipResultLogging = false;
            runner.recordCompletedRouteCoverage = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(runner);
            var scene = runner.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            const string scenePath = "Assets/Scenes/RouteCoverageEvaluation.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new IOException("Could not save the isolated evaluation scene.");

            EditorSceneManager.OpenScene(scenePath);
            var saved = UnityEngine.Object.FindObjectsOfType<WarehouseModelTestRunner>().Single();
            if (!saved.recordCompletedRouteCoverage || saved.resultsFolder != Output ||
                saved.trialsPerModel != Trials || saved.durationSecondsPerTrial != Seconds ||
                !saved.models.Select(model => model.name).SequenceEqual(pending.Select(model => model.model)))
                throw new IOException("The isolated scene did not retain route coverage settings.");
            Debug.Log($"[RouteCoverageJob] {models[0].config}: {pending.Length} models, {Trials} trials of {Seconds}s.");
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Fail(error); }
    }

    static string ResultDirectory(Model model) => Path.Combine(Output, model.config, model.model);

    static bool IsComplete(Model model)
    {
        string folder = ResultDirectory(model);
        string log = Path.Combine(folder, "logTest.csv");
        if (!File.Exists(log)) return false;
        string[] lines = File.ReadAllLines(log);
        if (lines.Length != Trials + 1) return false;
        for (int i = 1; i <= Trials; i++)
        {
            string[] row = lines[i].Split(',');
            if (row.Length != 18 || row[0] != model.model || row[2] != i.ToString() ||
                !float.TryParse(row[12], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float seconds) ||
                Math.Abs(seconds - Seconds) >= .01f || row[16] != "simulation_duration_target" ||
                !File.Exists(Path.Combine(folder, $"route_coverage_trial_{i:D2}.csv")))
                return false;
        }
        return true;
    }

    static void FinishGroup()
    {
        try
        {
            int group = SessionState.GetInt(Group, 0);
            Model[][] groups = Groups;
            if (groups[group].Any(model => !IsComplete(model)))
                throw new IOException($"Incomplete route coverage for {groups[group][0].config}.");
            if (group + 1 < groups.Length)
            {
                SessionState.SetInt(Group, group + 1);
                EditorApplication.delayCall += StartGroup;
                return;
            }
            SessionState.EraseBool(Active);
            File.WriteAllText(Path.Combine(Output, "completed.txt"), $"{groups.Sum(g => g.Length) * Trials} completed trials.");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    static void Fail(Exception error)
    {
        SessionState.EraseBool(Active);
        File.WriteAllText(Path.Combine(Output, "failure.txt"), error.ToString());
        Debug.LogException(error);
        EditorApplication.Exit(1);
    }
}
