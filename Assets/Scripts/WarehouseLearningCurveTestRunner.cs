using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Barracuda;
using UnityEngine;

/// <summary>
/// Selects a fixed set of learning-curve checkpoints for one Config, then uses the
/// ordinary test runner's trial loop and Config fingerprint checks.
/// </summary>
[DefaultExecutionOrder(-2000)]
public class WarehouseLearningCurveTestRunner : WarehouseModelTestRunner
{
    [Header("Learning-curve checkpoint selection")]
    [Tooltip("Run once for each Config. The normal runner cannot change Config midway through a batch.")]
    public string curveConfigId = "None_v4";
    public string runPrefix = "wh_small2Gate_curve_";
    public int[] trainerSeeds = { 1, 2, 3 };
    public int[] milestoneMillions = { 1, 2, 5, 10, 20, 35, 50 };
    [Tooltip("Separates these checkpoint test outputs from other evaluation batches.")]
    public string evaluationId = "learning_curve_v1";
    public bool skipCompletedCheckpoints = true;
    [Tooltip("Leave off for faster learning-efficiency sweeps; CSV and test provenance are still saved.")]
    public bool writePheromoneReports = false;

    readonly Dictionary<string, string> runIdByModelName = new Dictionary<string, string>();

    [Serializable]
    class CompletedCheckpoint
    {
        public string modelName;
        public string runId;
        public string configId;
        public string evaluationId;
        public int trialsPerModel;
        public string stopCondition;
        public int completedTasksPerTrial;
        public float durationSecondsPerTrial;
        public float safetyTimeoutSecondsPerTrial;
        public bool reseedEachTrial;
        public int baseTrialSeed;
        public bool deterministicInference;
        public bool pheromoneObservationsMasked;
        public bool writePheromoneReports;
        public bool recordNoneRouteMaps;
    }

    protected override bool PrepareModelsForTest(out string reason)
    {
        reason = string.Empty;
        runIdByModelName.Clear();
        if (configSource != WarehouseTestConfigSource.AutoFromTrainingRecord)
        {
            reason = "Learning-curve tests require Auto From Training Record.";
            return false;
        }
        if (!SafeName(curveConfigId) || !SafeName(runPrefix) || !SafeName(evaluationId))
        {
            reason = "Config ID, run prefix, and evaluation ID may use only letters, digits, _ and -.";
            return false;
        }
        if (trainerSeeds == null || trainerSeeds.Length == 0 ||
            milestoneMillions == null || milestoneMillions.Length == 0)
        {
            reason = "Trainer Seeds and Milestone Millions must not be empty.";
            return false;
        }

#if UNITY_EDITOR
        var selected = new List<NNModel>();
        var uniqueSeeds = new HashSet<int>();
        var uniqueMilestones = new HashSet<int>();
        foreach (int million in milestoneMillions)
            if (million < 1 || !uniqueMilestones.Add(million))
            {
                reason = $"Invalid or repeated milestone: {million} million steps.";
                return false;
            }

        foreach (int seed in trainerSeeds)
        {
            if (seed < 0 || !uniqueSeeds.Add(seed))
            {
                reason = $"Invalid or repeated trainer seed: {seed}.";
                return false;
            }
            string runId = $"{runPrefix}{curveConfigId}_{seed:D2}";
            string assetFolder = $"Assets/Models/{runId}";
            if (!UnityEditor.AssetDatabase.IsValidFolder(assetFolder))
            {
                reason = $"Checkpoint asset folder is missing: {assetFolder}";
                return false;
            }

            var candidates = new List<KeyValuePair<long, NNModel>>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:NNModel", new[] { assetFolder }))
            {
                string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetDirectoryName(assetPath).Replace('\\', '/'), assetFolder,
                                   StringComparison.Ordinal)) continue;
                string modelName = Path.GetFileNameWithoutExtension(assetPath);
                Match match = Regex.Match(modelName, $"^{Regex.Escape(runId)}_step_([0-9]+)$");
                if (!match.Success || !long.TryParse(match.Groups[1].Value, out long step)) continue;
                NNModel model = UnityEditor.AssetDatabase.LoadAssetAtPath<NNModel>(assetPath);
                if (model != null) candidates.Add(new KeyValuePair<long, NNModel>(step, model));
            }
            if (candidates.Count == 0)
            {
                reason = $"No imported checkpoint ONNX assets found in {assetFolder}.";
                return false;
            }

            foreach (int million in milestoneMillions)
            {
                long target = million * 1000000L;
                KeyValuePair<long, NNModel> nearest = candidates[0];
                foreach (var candidate in candidates)
                    if (Math.Abs(candidate.Key - target) < Math.Abs(nearest.Key - target) ||
                        (Math.Abs(candidate.Key - target) == Math.Abs(nearest.Key - target) &&
                         candidate.Key < nearest.Key)) nearest = candidate;
                if (Math.Abs(nearest.Key - target) > 500000L)
                {
                    reason = $"No checkpoint within 500,000 steps of {million}M for {runId}.";
                    return false;
                }
                if (runIdByModelName.ContainsKey(nearest.Value.name))
                {
                    reason = $"Two milestones selected the same checkpoint: {nearest.Value.name}.";
                    return false;
                }
                selected.Add(nearest.Value);
                runIdByModelName.Add(nearest.Value.name, runId);
                Debug.Log($"[LearningCurveTest] {runId}: {million}M -> {nearest.Key} ({nearest.Value.name})");
            }
        }
        models = selected.ToArray();
        testBatchId = $"checkpoint_eval_{evaluationId}_{curveConfigId}";
        Debug.Log($"[LearningCurveTest] Selected {models.Length} models for {curveConfigId}; " +
                  $"trials={trialsPerModel}, duration={durationSecondsPerTrial}s, evaluation={evaluationId}.");
        return true;
#else
        reason = "Automatic checkpoint selection currently runs in Unity Editor only.";
        return false;
#endif
    }

    protected override bool TryFindTrainingProvenancePath(string modelName, out string path, out string reason)
    {
        path = string.Empty;
        if (!runIdByModelName.TryGetValue(modelName, out string runId))
        {
            reason = $"Checkpoint model was not selected from the learning-curve folders: {modelName}.";
            return false;
        }
        return base.TryFindTrainingProvenancePath(runId, out path, out reason);
    }

    protected override string GetResultDirectory(string modelName, string trainingProvenancePath)
    {
        string evaluationDirectory = Path.Combine(Path.GetDirectoryName(trainingProvenancePath),
                                                 "checkpoint_tests", evaluationId);
        string legacy = Path.Combine(evaluationDirectory, modelName);
        Match checkpoint = Regex.Match(modelName, "_step_([0-9]+)$");
        if (!checkpoint.Success) return legacy;
        string compact = Path.Combine(evaluationDirectory, "step_" + checkpoint.Groups[1].Value);

        // Reuse completed historical evaluations unchanged. The JSON and CSV keep
        // the full model/run identities, so new image reports need not repeat the
        // run ID in the directory name (which exceeded Windows MAX_PATH).
        if (File.Exists(Path.Combine(legacy, "completed_checkpoint.json"))) return legacy;
        if (writePheromoneReports || Directory.Exists(compact)) return compact;
        return legacy;
    }

    protected override bool TrySkipCompletedModel(NNModel model, string provenancePath,
                                                  out bool skip, out string reason)
    {
        skip = false;
        reason = string.Empty;
        if (skipResultLogging) return true;
        string resultDir = GetResultDirectory(model.name, provenancePath);
        string marker = Path.Combine(resultDir, "completed_checkpoint.json");
        if (!File.Exists(marker))
        {
            if (Directory.Exists(resultDir))
            {
                try
                {
                    string backupRoot = Path.Combine(Path.GetDirectoryName(resultDir), "_incomplete");
                    Directory.CreateDirectory(backupRoot);
                    string backup;
                    do
                    {
                        backup = Path.Combine(backupRoot, Path.GetFileName(resultDir) + "_" +
                            Guid.NewGuid().ToString("N").Substring(0, 8));
                    } while (Directory.Exists(backup));
                    Directory.Move(resultDir, backup);
                    Debug.LogWarning($"[LearningCurveTest] Saved incomplete result to {backup}; retrying {model.name} from trial 1.");
                }
                catch (Exception error)
                {
                    reason = $"Could not preserve incomplete result for {model.name}: {error.Message}";
                    return false;
                }
            }
            return true;
        }
        CompletedCheckpoint previous;
        try { previous = JsonUtility.FromJson<CompletedCheckpoint>(File.ReadAllText(marker, Encoding.UTF8)); }
        catch (Exception error)
        {
            reason = $"Cannot read completed checkpoint marker: {error.Message}";
            return false;
        }
        CompletedCheckpoint expected = CompletionFor(model, provenancePath);
        if (previous == null || JsonUtility.ToJson(previous) != JsonUtility.ToJson(expected))
        {
            reason = $"Existing checkpoint result has different test settings: {resultDir}. Change Evaluation ID.";
            return false;
        }
        string csv = Path.Combine(resultDir, "logTest.csv");
        if (!File.Exists(csv) || File.ReadAllLines(csv).Length != trialsPerModel + 1 ||
            !File.Exists(Path.Combine(resultDir, "test_experiment.json")))
        {
            reason = $"Completed checkpoint marker is missing its CSV or provenance: {resultDir}";
            return false;
        }
        if (skipCompletedCheckpoints)
        {
            skip = true;
            Debug.Log($"[LearningCurveTest] Reusing completed {model.name}: {resultDir}");
        }
        else
        {
            reason = $"Checkpoint already completed: {resultDir}. Enable Skip Completed Checkpoints or change Evaluation ID.";
            return false;
        }
        return true;
    }

    protected override bool TryRecordCompletedModel(NNModel model, string provenancePath, out string reason)
    {
        reason = string.Empty;
        if (skipResultLogging) return true;
        try
        {
            string resultDir = GetResultDirectory(model.name, provenancePath);
            File.WriteAllText(Path.Combine(resultDir, "completed_checkpoint.json"),
                              JsonUtility.ToJson(CompletionFor(model, provenancePath), true), Encoding.UTF8);
            return true;
        }
        catch (Exception error)
        {
            reason = $"Could not record completed checkpoint: {error.Message}";
            return false;
        }
    }

    protected override bool ShouldWritePheromoneReports()
    {
        return writePheromoneReports;
    }

    CompletedCheckpoint CompletionFor(NNModel model, string provenancePath)
    {
        return new CompletedCheckpoint
        {
            modelName = model.name,
            runId = Path.GetFileName(Path.GetDirectoryName(provenancePath)),
            configId = curveConfigId,
            evaluationId = evaluationId,
            trialsPerModel = trialsPerModel,
            stopCondition = stopCondition.ToString(),
            completedTasksPerTrial = completedTasksPerTrial,
            durationSecondsPerTrial = durationSecondsPerTrial,
            safetyTimeoutSecondsPerTrial = safetyTimeoutSecondsPerTrial,
            reseedEachTrial = reseedEachTrial,
            baseTrialSeed = baseTrialSeed,
            deterministicInference = deterministicInference,
            pheromoneObservationsMasked = PheromoneObservationsMasked,
            writePheromoneReports = writePheromoneReports,
            recordNoneRouteMaps = RecordNoneRouteMapsEnabled
        };
    }

    static bool SafeName(string value)
    {
        return !string.IsNullOrEmpty(value) && Regex.IsMatch(value, "^[A-Za-z0-9_-]+$");
    }
}
