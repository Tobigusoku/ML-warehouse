using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum WarehousePheromoneMode
{
    None = 0,
    Shared = 1,
    TaskSeparated = 3,
    SubtaskSeparated = 4
}

public enum WarehousePheromoneContent
{
    Scalar = 0,
    Directional = 1
}

public enum WarehousePheromoneDepositTiming
{
    EveryStep = 0,
    OnTaskCompleted = 1
}

public enum WarehousePheromoneObservationFormat
{
    LegacyScalar9 = 0,
    VectorField27 = 1
}

public enum WarehouseRayObservationFormat
{
    LegacyRay12 = 0,
    FrontDynamic19 = 1
}

[Serializable]
public class WarehouseExperimentProvenance
{
    public string runId;
    public string trainerSeed;
    public bool usePreset;
    public string presetId;
    public string presetAssetName;
    public string presetAssetGuid;
    public string presetContentHash;
    public string configFingerprintVersion;
    public string environmentPresetId;
    public string environmentPresetAssetName;
    public string environmentPresetAssetGuid;
    public string environmentPresetContentHash;
    public string sceneName;
    public string savedAt;
    public int environmentInstanceCount;
    public int totalAgentInstances;
    public WarehouseEnvironmentInstanceRecord[] environmentInstances;
}

[Serializable]
public class WarehouseEnvironmentInstanceRecord
{
    public string environmentPath;
    public int configuredAgentCount;
    public int effectiveAgentCount;
    public int layoutRecordVersion;
    public string layoutSource;
    public int warehouseWidth;
    public int warehouseDepth;
    public int generatedShelfCount;
    public int gateCount;
    public bool addShelfCollider;
    public string shelfColliderLayer;
    public string shelfColliderTag;
    public int generatedFixedObstacleCount;
    public WarehouseFixedObstacle[] fixedObstacles;
}

/// <summary>
/// Immutable experiment source data. Runtime components copy values from this asset;
/// the asset itself is never modified during play.
/// </summary>
[CreateAssetMenu(fileName = "WarehouseExperimentConfig", menuName = "Warehouse/Experiment Config")]
public class WarehouseExperimentConfig : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("実験設定を識別するID。比較条件やバージョンが変わる場合は新しいIDとアセットを作成します。")]
    public string configId = "experiment_v1";

    [Header("Pheromone")]
    [Tooltip("マップの共有範囲。None=使用しない、Shared=全タスク共通、TaskSeparated=入口×棚×出口、SubtaskSeparated=入口→棚と棚→出口を別マップにします。")]
    public WarehousePheromoneMode pheromoneMode = WarehousePheromoneMode.TaskSeparated;
    [Tooltip("セルに蓄積する情報。Scalar=通過量、Directional=通過量と移動方向。Directionalではフェロモン報酬はありません。")]
    public WarehousePheromoneContent pheromoneContent = WarehousePheromoneContent.Scalar;
    [Tooltip("EveryStep=移動中に分泌、OnTaskCompleted=出口到達時に成功した往復経路の各セルへ1回ずつ分泌します。")]
    public WarehousePheromoneDepositTiming pheromoneDepositTiming = WarehousePheromoneDepositTiming.EveryStep;
    [Tooltip("Agentへ渡すフェロモン観測。LegacyScalar9=周囲9セルの強度、VectorField27=各セルの強度とAgent基準の方向。障害物観測方式と組み合わせた入力数をONNXと一致させてください。")]
    public WarehousePheromoneObservationFormat pheromoneObservationFormat =
        WarehousePheromoneObservationFormat.LegacyScalar9;
    [Tooltip("即時方式では1ステップ、成功経路方式では各フェーズの各訪問セルへ加えるフェロモン量。")]
    public float pheromoneSecretionAmount = 1f;
    [Tooltip("蒸発処理1回あたりに減る割合。0=蒸発なし、1=全量消去。")]
    [Range(0f, 1f)] public float pheromoneEvaporationRate = 0.05f;
    [Tooltip("蒸発処理の間隔（FixedUpdate回数）。0以下では蒸発しません。")]
    public int pheromoneEvaporationInterval = 100;
    [Tooltip("フェロモン値の下限。")]
    public float pheromoneMinValue = 0f;
    [Tooltip("フェロモン値の上限。蓄積時にこの値を超えないよう制限します。")]
    public float pheromoneMaxValue = 1000000f;
    [Tooltip("Scalar時のフェロモン報酬倍率。Directional時は報酬を与えません。")]
    public float pheromoneRewardScale = 0.0002f;
    [Tooltip("フェロモンマップの1セルの幅（m）。小さいほどマップが細かくなります。")]
    public float pheromoneCellSize = 2f;
    [Tooltip("Directional時、これ未満の移動距離は方向の分泌に使いません（m）。")]
    [Min(0f)] public float directionalMovementThreshold = 0.01f;
    [Tooltip("VectorField27の強度観測を正規化するときの基準上限。フェロモン値の蓄積上限とは別です。")]
    [Min(0.001f)] public float pheromoneObservationNormalizationMax = 1000f;

    [Header("Environment preset")]
    [Tooltip("倉庫形状を定義するEnvironment Preset。指定すると下の旧形式の倉庫設定より優先されます。")]
    public WarehouseEnvironmentPreset environmentPreset;

    [Header("Legacy environment values")]
    [Tooltip("旧形式の倉庫プリセット。Environment Preset指定時は使われません。新規実験ではEnvironment Presetを使用してください。")]
    public WarehousePreset warehousePreset = WarehousePreset.Custom;
    [Tooltip("旧項目: 倉庫の横幅（X方向、m）。Environment Preset指定時は使われません。")]
    public int warehouseWidth = 20;
    [Tooltip("旧項目: 倉庫の奥行き（Z方向、m）。Environment Preset指定時は使われません。")]
    public int warehouseDepth = 55;
    [Tooltip("旧項目: 壁の高さ（m）。Environment Preset指定時は使われません。")]
    public float wallHeight = 5f;
    [Tooltip("旧項目: 棚の列数。Environment Preset指定時は使われません。")]
    public int shelfRows = 1;
    [Tooltip("旧項目: 1列あたりの棚数。Environment Preset指定時は使われません。")]
    public int shelvesPerRow = 3;
    [Tooltip("旧項目: 棚の幅（Z方向、m）。Environment Preset指定時は使われません。")]
    public float shelfWidth = 8f;
    [Tooltip("旧項目: 棚の高さ（m）。Environment Preset指定時は使われません。")]
    public float shelfHeight = 3f;
    [Tooltip("旧項目: 棚の奥行き（X方向、m）。Environment Preset指定時は使われません。")]
    public float shelfDepth = 1.2f;
    [Tooltip("旧項目: 棚の列間の通路幅（m）。Environment Preset指定時は使われません。")]
    public float aisleWidth = 15f;
    [Tooltip("旧項目: 背中合わせの棚の間隔（m）。Environment Preset指定時は使われません。")]
    public float shelfSpacing = 1f;
    [Tooltip("旧項目: 同じ列の棚同士のZ方向の隙間（m）。Environment Preset指定時は使われません。")]
    public float shelfLateralGap = 10f;
    [Tooltip("旧項目: 棚を背中合わせの2列セットにするか。Environment Preset指定時は使われません。")]
    public bool shelfPaired = false;
    [Tooltip("旧項目: 棚の荷物を生成する確率（0～1）。Environment Preset指定時は使われません。")]
    public float crateSpawnChance = 0f;
    [Tooltip("旧項目: 床にパレットを生成する確率（0～1）。Environment Preset指定時は使われません。")]
    public float palletSpawnChance = 0f;
    [Tooltip("旧項目: ゲートの幅（m）。Environment Preset指定時は使われません。")]
    public float doorWidth = 20f;
    [Tooltip("旧項目: ゲートの高さ（m）。Environment Preset指定時は使われません。")]
    public float doorHeight = 3.5f;
    [Tooltip("旧項目: 西側にゲートを作るか。Environment Preset指定時は使われません。")]
    public bool doorWest = false;
    [Tooltip("旧項目: 東側にゲートを作るか。Environment Preset指定時は使われません。")]
    public bool doorEast = false;
    [Tooltip("旧項目: 南側にゲートを作るか。Environment Preset指定時は使われません。")]
    public bool doorSouth = true;
    [Tooltip("旧項目: 北側にゲートを作るか。Environment Preset指定時は使われません。")]
    public bool doorNorth = true;
    [Tooltip("旧項目: ゲート外側のプラットフォームの奥行き（m）。Environment Preset指定時は使われません。")]
    public float entrancePlatformDepth = 5f;
    [Tooltip("旧項目: 柱を生成するか。Environment Preset指定時は使われません。")]
    public bool generatePillars = false;
    [Tooltip("旧項目: 柱の太さ（m）。Environment Preset指定時は使われません。")]
    public float pillarSize = 0.4f;
    [Tooltip("旧項目: 柱のX方向の配置間隔（m）。Environment Preset指定時は使われません。")]
    public float pillarSpacingX = 8f;
    [Tooltip("旧項目: 柱のZ方向の配置間隔（m）。Environment Preset指定時は使われません。")]
    public float pillarSpacingZ = 8f;
    [Tooltip("旧項目: 柱を壁から離す距離（m）。Environment Preset指定時は使われません。")]
    public float pillarWallMargin = 2f;
    [Tooltip("旧項目: 棚と重なる柱を生成しないか。Environment Preset指定時は使われません。")]
    public bool pillarAvoidShelves = true;
    [Tooltip("旧項目: 棚と柱の間に確保する余裕（m）。Environment Preset指定時は使われません。")]
    public float pillarShelfClearance = 0.5f;
    [Tooltip("旧項目: 倉庫生成用のUnity乱数シード。0=毎回変動。Environment Preset指定時は使われません。Trainerのseedとは別です。")]
    public int environmentSeed = 0;

    [Header("Agents and assignment")]
    [Min(1)]
    [Tooltip("1倉庫環境あたりのAgent数。Play時に不足分を複製し、余分な配置Agentを無効化します。")]
    public int agentCount = 16;
    [Tooltip("タスク割り当て時、複数Agentが同じ棚を選ばないようにする。棚数不足時は重複する場合があります。")]
    public bool avoidDuplicateShelves = true;
    [Tooltip("ゲート上のAgentスポーン位置の間隔（m）。")]
    public float slotSpacing = 1.5f;

    [Header("Agent movement and rewards")]
    [Tooltip("Agentの移動加速度。大きいほど早く加速します。")]
    public float moveAccel = 30f;
    [Tooltip("Agentの最高移動速度（m/s）。")]
    public float maxSpeed = 5f;
    [Tooltip("Agentの最大旋回速度（度/s）。")]
    public float turnSpeed = 150f;
    [Tooltip("AgentのRigidbodyの質量。")]
    public float robotMass = 10f;
    [Tooltip("Agentの直線移動にかかる抵抗（Rigidbody.drag）。")]
    public float robotDrag = 1f;
    [Tooltip("Agentの回転にかかる抵抗（Rigidbody.angularDrag）。")]
    public float robotAngularDrag = 5f;
    [Tooltip("Raycast/SphereCastによる障害物観測の最大距離（m）。")]
    public float rayDistance = 10f;
    [Tooltip("障害物観測距離に加える相対ノイズの割合。0=ノイズなし。")]
    public float rayNoise = 0f;
    [Tooltip("周囲12方向の従来Ray観測、または前方180度を10度間隔で調べ、他Agentの相対速度も渡す19方向のSphereCast観測。後者は観測数が変わるため新しいONNXの学習が必要です。")]
    public WarehouseRayObservationFormat rayObservationFormat = WarehouseRayObservationFormat.LegacyRay12;
    [Tooltip("配送中、棚のアクセス位置に到達したとみなす距離（m）。")]
    public float dropRange = 1.5f;
    [Tooltip("帰還中、選択した出口ゲートの線分に到達したとみなす距離（m）。")]
    public float exitRange = 1.5f;
    [Tooltip("棚への到達判定で、棚の裏側からのアクセスも許可するか。")]
    public bool allowBackAccess = true;
    [Tooltip("対象の棚に荷物を置いたときの報酬。")]
    public float rewardDropAtShelf = 50f;
    [Tooltip("選択した出口ゲートへ帰還し、搬送を完了したときの報酬。")]
    public float rewardExitComplete = 100f;
    [Tooltip("壁に衝突した際のペナルティ。通常は負の値を指定します。")]
    public float penaltyWallHit = -1f;
    [Tooltip("壁に押し付け続けたとき、各ステップで与えるペナルティ。")]
    public float penaltyWallStay = -0.1f;
    [Tooltip("Agent同士の接触1回につき、双方に与えるペナルティ。接触継続中は重複計上しません。")]
    public float penaltyAgentCollision = -5f;
    [Tooltip("Agentと押し合い続けたときの毎ステップ罰。接触停止時間が0の従来ルールで使用します。")]
    public float penaltyAgentStay = -0.1f;
    [Tooltip("Agent同士が接触したとき、双方を安全停止させるシミュレーション秒数。0=停止なしの従来ルール。")]
    [Min(0f)] public float agentContactStopSeconds = 1f;
    [Tooltip("Agentの行動ステップごとに与える時間経過ペナルティ。")]
    public float penaltyTimeStep = -0.001f;
    [Tooltip("Agentが床から落下したときのペナルティ。")]
    public float penaltyFall = -1f;
    [Tooltip("棚への過去最短距離を1m更新するごとの報酬倍率。0以下で無効。")]
    public float shelfApproachReward = 1f;
    [Tooltip("出口ゲートへの過去最短距離を1m更新するごとの報酬倍率。0以下で無効。")]
    public float exitApproachReward = 1f;
    [Tooltip("1エピソードの最大Agentステップ数。超えるとタイムアウトとして終了します。")]
    public int maxStepLimit = 50000;
    [Tooltip("最大ステップ数に達してタイムアウトしたときのペナルティ。")]
    public float penaltyTimeout = -100f;
}

/// <summary>
/// Applies one selected config to the runtime environment and records its provenance.
/// </summary>
public static class WarehouseExperimentRuntime
{
    public const string ConfigFingerprintVersion = "public-fields-v5";
    public const string PreviousConfigFingerprintVersion = "public-fields-v4";
    public const string OlderConfigFingerprintVersion = "public-fields-v3";
    public const string LegacyConfigFingerprintVersion = "public-fields-v2";
    private static readonly Dictionary<WarehouseGenerator, WarehouseTrainingManager> environments =
        new Dictionary<WarehouseGenerator, WarehouseTrainingManager>();
    private static readonly HashSet<WarehouseTrainingManager> readyManagers = new HashSet<WarehouseTrainingManager>();
    private static bool prepared;
    public static bool Failed { get; private set; }
    public static bool IsReady => recorded && !Failed;
    private static bool logged;
    private static bool recorded;
    private static WarehouseExperimentConfig activeConfig;
    private static bool activeUsePreset;
    public static int EnvironmentInstanceCount => environments.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuntimeState()
    {
        environments.Clear();
        readyManagers.Clear();
        prepared = logged = recorded = Failed = false;
        activeConfig = null;
        activeUsePreset = false;
    }

    public static string GetConfigAssetGuid(WarehouseExperimentConfig config)
    {
#if UNITY_EDITOR
        if (config == null) return string.Empty;
        string path = UnityEditor.AssetDatabase.GetAssetPath(config);
        return string.IsNullOrEmpty(path) ? string.Empty : UnityEditor.AssetDatabase.AssetPathToGUID(path);
#else
        return string.Empty;
#endif
    }

    public static string GetConfigContentHash(WarehouseExperimentConfig config)
    {
        return GetPublicFieldContentHash(config);
    }

    public static string GetConfigContentHash(WarehouseExperimentConfig config, string version)
    {
        if (version == LegacyConfigFingerprintVersion)
            return GetPublicFieldContentHash(config, nameof(WarehouseExperimentConfig.pheromoneDepositTiming),
                nameof(WarehouseExperimentConfig.agentContactStopSeconds), nameof(WarehouseExperimentConfig.rayObservationFormat));
        if (version == OlderConfigFingerprintVersion)
            return GetPublicFieldContentHash(config, nameof(WarehouseExperimentConfig.pheromoneDepositTiming),
                nameof(WarehouseExperimentConfig.rayObservationFormat));
        if (version == PreviousConfigFingerprintVersion)
            return GetPublicFieldContentHash(config, nameof(WarehouseExperimentConfig.pheromoneDepositTiming));
        return GetPublicFieldContentHash(config);
    }

    public static string GetEnvironmentPresetAssetGuid(WarehouseEnvironmentPreset preset)
    {
#if UNITY_EDITOR
        if (preset == null) return string.Empty;
        string path = UnityEditor.AssetDatabase.GetAssetPath(preset);
        return string.IsNullOrEmpty(path) ? string.Empty : UnityEditor.AssetDatabase.AssetPathToGUID(path);
#else
        return string.Empty;
#endif
    }

    public static string GetEnvironmentPresetContentHash(WarehouseEnvironmentPreset preset)
    {
        // Optional extension of the v5 format: preserve every old empty-layout hash.
        // A nonempty array is serialized fully below; array.ToString loses all geometry.
        if (preset != null && (preset.fixedObstacles == null || preset.fixedObstacles.Length == 0))
            return GetPublicFieldContentHash(preset, nameof(WarehouseEnvironmentPreset.fixedObstacles));
        return GetPublicFieldContentHash(preset);
    }

    static string FixedObstacleContent(WarehouseFixedObstacle[] obstacles)
    {
        var content = new StringBuilder();
        foreach (var item in obstacles)
        {
            if (item == null) { content.Append("<null>;"); continue; }
            string label = item.label ?? string.Empty;
            content.Append(label.Length).Append(':').Append(label).Append(':')
                .Append(item.enabled ? '1' : '0').Append(':')
                .Append(item.centerXZ.x.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(item.centerXZ.y.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(item.sizeXZ.x.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(item.sizeXZ.y.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(item.height.ToString("R", CultureInfo.InvariantCulture)).Append(';');
        }
        return content.ToString();
    }

    static string GetPublicFieldContentHash(object target, params string[] excludedFields)
    {
        if (target == null) return string.Empty;

        var fields = new List<FieldInfo>(target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public));
        fields.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
        var content = new StringBuilder();
        foreach (FieldInfo field in fields)
        {
            if (Array.IndexOf(excludedFields, field.Name) >= 0) continue;
            // Unity object references have instance-specific serialization. Their identity and
            // content are recorded separately in the provenance JSON.
            if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType)) continue;
            object value = field.GetValue(target);
            string valueText = value is WarehouseFixedObstacle[] obstacles ? FixedObstacleContent(obstacles) :
                value is IFormattable formattable
                ? formattable.ToString(null, CultureInfo.InvariantCulture)
                : value?.ToString() ?? "<null>";
            content.Append(field.Name).Append(':').Append(valueText.Length).Append(':').Append(valueText).Append('\n');
        }

        byte[] bytes = Encoding.UTF8.GetBytes(content.ToString());
        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] hash = sha256.ComputeHash(bytes);
            var builder = new StringBuilder(hash.Length * 2);
            foreach (byte value in hash)
                builder.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }
    }

    public static void ApplyToEnvironment(WarehouseGenerator generator)
    {
        if (Failed) throw new InvalidOperationException("Experiment startup has already failed.");
        if (prepared)
        {
            if (!environments.ContainsKey(generator))
                Fail("Environments added after startup are not supported. Place all environments before Play.");
            return;
        }

        try
        {
            // All test runners select their configs before any Generator.Awake executes.
            var generators = new List<WarehouseGenerator>();
            foreach (var candidate in UnityEngine.Object.FindObjectsOfType<WarehouseGenerator>())
                if (IsConfiguredActive(candidate)) generators.Add(candidate);
            generators.Sort((a, b) => string.CompareOrdinal(GetEnvironmentPath(a.transform), GetEnvironmentPath(b.transform)));
            PrepareEnvironments(generators);
        }
        catch (Exception error)
        {
            Fail(error.Message);
        }
    }

    static void PrepareEnvironments(List<WarehouseGenerator> generators)
    {
        if (generators.Count == 0) throw new InvalidOperationException("No active warehouse environments were found.");
        string requestedConfigId = Environment.GetEnvironmentVariable("WAREHOUSE_EXPERIMENT_CONFIG_ID");
        if (!string.IsNullOrEmpty(requestedConfigId))
        {
            WarehouseExperimentConfigCatalog catalog =
                Resources.Load<WarehouseExperimentConfigCatalog>("WarehouseExperimentConfigCatalog");
            if (catalog == null)
                throw new InvalidOperationException("WarehouseExperimentConfigCatalog is missing from Resources in this Player build.");
            WarehouseExperimentConfig selected = catalog.Find(requestedConfigId);
            foreach (WarehouseGenerator generator in generators)
            {
                generator.useExperimentConfig = true;
                generator.experimentConfig = selected;
            }
        }
        WarehouseGenerator first = generators[0];
        activeUsePreset = first.useExperimentConfig;
        activeConfig = activeUsePreset ? first.experimentConfig : null;
        var roots = new HashSet<Transform>();

        foreach (WarehouseGenerator g in generators)
        {
            if (g.useExperimentConfig != activeUsePreset ||
                (activeUsePreset && g.experimentConfig != activeConfig))
                throw new InvalidOperationException($"{GetEnvironmentPath(g.transform)}: all parallel environments must select the same config asset and Use Experiment Config setting.");
            if (g.useExperimentConfig && g.experimentConfig == null)
                throw new InvalidOperationException($"{g.name}: Use Experiment Config is enabled but Experiment Config is empty.");
            if (GetRunId(g) != GetRunId(first))
                throw new InvalidOperationException($"{g.name}: parallel environments have different experiment run IDs.");
            if (activeUsePreset && (g.addShelfCollider != first.addShelfCollider ||
                g.shelfColliderLayer != first.shelfColliderLayer || g.shelfColliderTag != first.shelfColliderTag))
                throw new InvalidOperationException($"{g.name}: parallel environments have different shelf collision settings on their Generators.");

            Transform root = GetEnvironmentRoot(g);
            var managers = root.GetComponentsInChildren<WarehouseTrainingManager>(true);
            if (!roots.Add(root) || managers.Length != 1 || !IsConfiguredActive(managers[0]) ||
                managers[0].warehouseGenerator != g)
                throw new InvalidOperationException($"{GetEnvironmentPath(root)}: each environment must contain one active manager referencing its own generator.");
            var pheromones = root.GetComponentsInChildren<WarehousePheromone>(true);
            if (pheromones.Length != 1 || !IsConfiguredActive(pheromones[0]) ||
                pheromones[0].gameObject != managers[0].gameObject ||
                (pheromones[0].warehouseGenerator != null && pheromones[0].warehouseGenerator != g))
                throw new InvalidOperationException($"{GetEnvironmentPath(root)}: put one active WarehousePheromone on the manager, referencing the local generator.");
            if (managers[0].envRoot != null && managers[0].envRoot != root)
                throw new InvalidOperationException($"{GetEnvironmentPath(root)}: manager Env Root must reference this environment's root.");
            ValidateAgentRoster(g, managers[0], true);
            environments.Add(g, managers[0]);
        }

        // Validate every environment before mutating any runtime settings.
        foreach (var entry in environments)
        {
            WarehouseGenerator g = entry.Key;
            WarehouseTrainingManager manager = entry.Value;
            if (g.useExperimentConfig)
            {
                ApplyGeneratorLayout(g, g.experimentConfig);
                ApplyManager(manager, g.experimentConfig);
                ApplyPheromone(manager.GetComponent<WarehousePheromone>(), g.experimentConfig);
            }
            else
            {
                manager.configuredAgentCount = 0;
            }
            foreach (var agent in manager.robotAgents)
            {
                agent.trainingManager = manager;
                agent.pheromone = manager.GetComponent<WarehousePheromone>();
                agent.envRoot = GetEnvironmentRoot(g);
                if (g.useExperimentConfig) ApplyAgent(agent, g.experimentConfig);
            }
        }
        prepared = true;
    }

    static Transform GetEnvironmentRoot(WarehouseGenerator g)
    {
        return g.transform.parent != null ? g.transform.parent : g.transform;
    }

    static bool IsConfiguredActive(Behaviour component)
    {
        // Later execution-order components have not received OnEnable during Generator.Awake.
        return component.enabled && component.gameObject.activeInHierarchy;
    }

    static string GetEnvironmentPath(Transform transform)
    {
        string path = transform.name + "[" + transform.GetSiblingIndex() + "]";
        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "[" + transform.GetSiblingIndex() + "]/" + path;
        }
        return transform.gameObject.scene.name + "/" + path;
    }

    static void ValidateAgentRoster(WarehouseGenerator g, WarehouseTrainingManager manager, bool allowPendingSpawn)
    {
        string path = GetEnvironmentPath(GetEnvironmentRoot(g));
        var unique = new HashSet<WarehouseRobotAgent>();
        foreach (var agent in manager.robotAgents)
        {
            if (agent == null || !IsConfiguredActive(agent) || !unique.Add(agent) ||
                !agent.transform.IsChildOf(GetEnvironmentRoot(g)) ||
                (agent.trainingManager != null && agent.trainingManager != manager))
                throw new InvalidOperationException($"{path}: Robot Agents contains a missing, disabled, duplicate, or foreign agent. Check the manager's list.");
        }
        foreach (var agent in GetEnvironmentRoot(g).GetComponentsInChildren<WarehouseRobotAgent>(true))
            if (IsConfiguredActive(agent) && !unique.Contains(agent))
                throw new InvalidOperationException($"{path}: active agent {agent.name} is absent from the manager's Robot Agents list.");

        int expected = g.useExperimentConfig ? g.experimentConfig.agentCount : 0;
        if (g.useExperimentConfig && expected <= 0)
            throw new InvalidOperationException($"{path}: Config Agent Count must be greater than zero.");
        if (allowPendingSpawn && g.useExperimentConfig) return;
        if (allowPendingSpawn && unique.Count == 0 && manager.autoSpawnCount > 0) return;
        if (unique.Count == 0 || (g.useExperimentConfig && unique.Count != expected))
            throw new InvalidOperationException($"{path}: Config Agent Count={expected}, effective agents={unique.Count} after runtime reconciliation.");
    }

    public static void NotifyEnvironmentReady(WarehouseTrainingManager manager)
    {
        if (Failed) return;
        try
        {
            WarehouseGenerator g = manager.warehouseGenerator;
            if (!prepared || g == null || !environments.TryGetValue(g, out var registered) || registered != manager)
                throw new InvalidOperationException($"{manager.name}: manager was not included in environment startup validation.");
            ValidateAgentRoster(g, manager, false);
            readyManagers.Add(manager);
            if (readyManagers.Count != environments.Count) return;
            LogEffective(activeConfig, activeUsePreset, g);
            Record(g, activeConfig, activeUsePreset);
        }
        catch (Exception error)
        {
            Fail(error.Message);
        }
    }

    public static void Fail(string reason)
    {
        Failed = true;
        Debug.LogError("[ExperimentConfig] Startup stopped: " + reason);
        foreach (var g in UnityEngine.Object.FindObjectsOfType<WarehouseGenerator>())
            GetEnvironmentRoot(g).gameObject.SetActive(false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(1);
#endif
        throw new InvalidOperationException(reason);
    }

    static WarehouseEnvironmentInstanceRecord[] GetInstanceRecords()
    {
        var records = new List<WarehouseEnvironmentInstanceRecord>();
        foreach (var entry in environments)
        {
            WarehouseGenerator g = entry.Key;
            records.Add(new WarehouseEnvironmentInstanceRecord
            {
                environmentPath = GetEnvironmentPath(GetEnvironmentRoot(g)),
                configuredAgentCount = entry.Value.configuredAgentCount,
                effectiveAgentCount = entry.Value.robotAgents.Count,
                layoutRecordVersion = 1,
                layoutSource = GetLayoutSource(g),
                warehouseWidth = g.warehouseWidth,
                warehouseDepth = g.warehouseDepth,
                generatedShelfCount = g.GeneratedShelves.Count,
                gateCount = g.GateCount,
                addShelfCollider = g.addShelfCollider,
                shelfColliderLayer = g.shelfColliderLayer,
                shelfColliderTag = g.shelfColliderTag,
                generatedFixedObstacleCount = g.GeneratedFixedObstacleCount,
                fixedObstacles = WarehouseFixedObstacle.Copy(g.fixedObstacles)
            });
        }
        records.Sort((a, b) => string.CompareOrdinal(a.environmentPath, b.environmentPath));
        return records.ToArray();
    }

    static string GetLayoutSource(WarehouseGenerator g)
    {
        if (g.useExperimentConfig && g.experimentConfig != null)
        {
            var c = g.experimentConfig;
            return c.environmentPreset != null ? "EnvironmentPreset:" + c.environmentPreset.name :
                c.warehousePreset != WarehousePreset.Custom ? "LegacyCodePreset:" + c.warehousePreset :
                "LegacyConfigValues";
        }
        return g.environmentPreset != null ? "ManualEnvironmentPreset:" + g.environmentPreset.name :
            g.preset != WarehousePreset.Custom ? "ManualCodePreset:" + g.preset : "Inspector";
    }

    public static void ApplyAgent(WarehouseRobotAgent agent, WarehouseExperimentConfig config)
    {
        if (agent == null || config == null) return;
        agent.moveAccel = config.moveAccel;
        agent.maxSpeed = config.maxSpeed;
        agent.turnSpeed = config.turnSpeed;
        agent.robotMass = config.robotMass;
        agent.robotDrag = config.robotDrag;
        agent.robotAngularDrag = config.robotAngularDrag;
        agent.rayDistance = config.rayDistance;
        agent.rayNoise = config.rayNoise;
        agent.ConfigureRayObservationFormat(config.rayObservationFormat);
        agent.dropRange = config.dropRange;
        agent.exitRange = config.exitRange;
        agent.allowBackAccess = config.allowBackAccess;
        agent.rewardDropAtShelf = config.rewardDropAtShelf;
        agent.rewardExitComplete = config.rewardExitComplete;
        agent.penaltyWallHit = config.penaltyWallHit;
        agent.penaltyWallStay = config.penaltyWallStay;
        agent.penaltyAgentCollision = config.penaltyAgentCollision;
        agent.penaltyAgentStay = config.penaltyAgentStay;
        agent.agentContactStopSeconds = config.agentContactStopSeconds;
        agent.penaltyTimeStep = config.penaltyTimeStep;
        agent.penaltyFall = config.penaltyFall;
        agent.shelfApproachReward = config.shelfApproachReward;
        agent.exitApproachReward = config.exitApproachReward;
        agent.maxStepLimit = config.maxStepLimit;
        agent.penaltyTimeout = config.penaltyTimeout;
        agent.ConfigurePheromoneObservationFormat(config.pheromoneObservationFormat);
    }

    public static void ApplyGeneratorLayout(WarehouseGenerator g, WarehouseExperimentConfig c)
    {
        if (g == null || c == null)
            throw new ArgumentNullException(g == null ? nameof(g) : nameof(c));
        if (c.environmentPreset != null)
        {
            g.ApplyEnvironmentPreset(c.environmentPreset);
            return;
        }

        g.environmentPreset = null;
        g.fixedObstacles = new WarehouseFixedObstacle[0];
        g.preset = c.warehousePreset;
        g.warehouseWidth = c.warehouseWidth;
        g.warehouseDepth = c.warehouseDepth;
        g.wallHeight = c.wallHeight;
        g.shelfRows = c.shelfRows;
        g.shelvesPerRow = c.shelvesPerRow;
        g.shelfWidth = c.shelfWidth;
        g.shelfHeight = c.shelfHeight;
        g.shelfDepth = c.shelfDepth;
        g.aisleWidth = c.aisleWidth;
        g.shelfSpacing = c.shelfSpacing;
        g.shelfLateralGap = c.shelfLateralGap;
        g.shelfPaired = c.shelfPaired;
        g.crateSpawnChance = c.crateSpawnChance;
        g.palletSpawnChance = c.palletSpawnChance;
        g.doorWidth = c.doorWidth;
        g.doorHeight = c.doorHeight;
        g.doorWest = c.doorWest;
        g.doorEast = c.doorEast;
        g.doorSouth = c.doorSouth;
        g.doorNorth = c.doorNorth;
        g.entrancePlatformDepth = c.entrancePlatformDepth;
        g.generatePillars = c.generatePillars;
        g.pillarSize = c.pillarSize;
        g.pillarSpacingX = c.pillarSpacingX;
        g.pillarSpacingZ = c.pillarSpacingZ;
        g.pillarWallMargin = c.pillarWallMargin;
        g.pillarAvoidShelves = c.pillarAvoidShelves;
        g.pillarShelfClearance = c.pillarShelfClearance;
        g.seed = c.environmentSeed;
    }

    static void ApplyManager(WarehouseTrainingManager m, WarehouseExperimentConfig c)
    {
        m.avoidDuplicateShelves = c.avoidDuplicateShelves;
        m.slotSpacing = c.slotSpacing;
        m.ConfigureAgentCountFromExperiment(c.agentCount);
    }

    static void ApplyPheromone(WarehousePheromone p, WarehouseExperimentConfig c)
    {
        p.cellSize = c.pheromoneCellSize;
        p.pheroQ = c.pheromoneSecretionAmount;
        p.evapRate = c.pheromoneEvaporationRate;
        p.evapInterval = c.pheromoneEvaporationInterval;
        p.rewardScale = c.pheromoneRewardScale;
        p.pheromoneMode = c.pheromoneMode;
        p.pheromoneContent = c.pheromoneContent;
        p.depositTiming = c.pheromoneDepositTiming;
        p.observationFormat = c.pheromoneObservationFormat;
        p.pheromoneMinValue = c.pheromoneMinValue;
        p.pheromoneMaxValue = c.pheromoneMaxValue;
        p.directionalMovementThreshold = c.directionalMovementThreshold;
        p.observationNormalizationMax = c.pheromoneObservationNormalizationMax;
        p.usePheromone = c.pheromoneMode != WarehousePheromoneMode.None;
    }

    static void LogEffective(WarehouseExperimentConfig c, bool preset, WarehouseGenerator g)
    {
        if (logged) return;
        logged = true;
        Transform root = g != null && g.transform.parent != null ? g.transform.parent : (g != null ? g.transform : null);
        WarehousePheromone p = root != null ? root.GetComponentInChildren<WarehousePheromone>(true) : null;
        WarehouseTrainingManager m = root != null ? root.GetComponentInChildren<WarehouseTrainingManager>(true) : null;
        string id = c != null ? c.configId : "manual-inspector";
        string mode = c != null ? c.pheromoneMode.ToString() : (p != null ? p.pheromoneMode.ToString() : "Inspector");
        string content = c != null ? c.pheromoneContent.ToString() : (p != null ? p.pheromoneContent.ToString() : "Inspector");
        string depositTiming = c != null ? c.pheromoneDepositTiming.ToString() :
            (p != null ? p.depositTiming.ToString() : "Inspector");
        string observations = c != null ? c.pheromoneObservationFormat.ToString() : (p != null ? p.observationFormat.ToString() : "Inspector");
        string rayObservations = c != null ? c.rayObservationFormat.ToString() :
            (m != null && m.robotAgents.Count > 0 ? m.robotAgents[0].rayObservationFormat.ToString() : "Inspector");
        float evap = c != null ? c.pheromoneEvaporationRate : (p != null ? p.evapRate : 0f);
        float q = c != null ? c.pheromoneSecretionAmount : (p != null ? p.pheroQ : 0f);
        int count = c != null ? c.agentCount : (m != null ? m.robotAgents.Count : 0);
        WarehouseRobotAgent sampleAgent = m != null && m.robotAgents.Count > 0 ? m.robotAgents[0] : null;
        float contactStop = c != null ? c.agentContactStopSeconds : (sampleAgent != null ? sampleAgent.agentContactStopSeconds : 0f);
        float contactPenalty = c != null ? c.penaltyAgentCollision : (sampleAgent != null ? sampleAgent.penaltyAgentCollision : 0f);
        WarehouseEnvironmentPreset environment = c != null ? c.environmentPreset : (g != null ? g.environmentPreset : null);
        Debug.Log("Experiment Config\n" +
                  $"ID: {id}\n" +
                  $"Source: {(preset ? "Preset" : "Inspector")}\n" +
                  $"Asset: {(c != null ? c.name : "(none)")}\n" +
                  $"Trainer Seed: {GetTrainerSeed()}\n" +
                  $"Pheromone Mode: {mode}\n" +
                  $"Pheromone Content: {content}\n" +
                  $"Pheromone Deposit Timing: {depositTiming}\n" +
                  $"Pheromone Observations: {observations}\n" +
                  $"Obstacle Observations: {rayObservations}\n" +
                  $"Evaporation Rate: {evap.ToString(CultureInfo.InvariantCulture)}\n" +
                  $"Secretion Amount: {q.ToString(CultureInfo.InvariantCulture)}\n" +
                   $"Agent Contact Stop Seconds: {contactStop.ToString(CultureInfo.InvariantCulture)}\n" +
                   $"Agent Contact Penalty per Agent: {contactPenalty.ToString(CultureInfo.InvariantCulture)}\n" +
                  $"Configured Agent Count per Environment: {count}\n" +
                  $"Environment Instances (this Unity process): {environments.Count}\n" +
                  $"Environment Preset: {(environment != null ? environment.name + " (" + environment.presetId + ")" : "Inspector / legacy values")}");
        if (preset && c != null && c.environmentPreset == null)
            Debug.LogWarning("[ExperimentConfig] No Environment Preset is assigned. The Config's legacy environment fields define the generated warehouse.");
        foreach (var instance in GetInstanceRecords())
            Debug.Log($"[ExperimentConfig] {instance.environmentPath}: layout={instance.layoutSource}, " +
                      $"size={instance.warehouseWidth}x{instance.warehouseDepth}, shelves={instance.generatedShelfCount}, " +
                      $"gates={instance.gateCount}, agents={instance.effectiveAgentCount}, " +
                      $"shelfCollider={instance.addShelfCollider}, layer={instance.shelfColliderLayer}, tag={instance.shelfColliderTag}");
    }

    static void Record(WarehouseGenerator g, WarehouseExperimentConfig c, bool preset)
    {
        if (recorded) return;
        var runner = GetEnvironmentRoot(g).GetComponent<WarehouseModelTestRunner>();
        if (runner != null && runner.isTestMode && runner.skipResultLogging)
        {
            recorded = true;
            return;
        }
        string runId = GetRunId(g);
        string scene = SceneManager.GetActiveScene().name;
        string dir = runner != null && runner.isTestMode
            ? runner.GetTestBatchRecordDirectory(runId)
            : GetRecordDirectory(runId, c != null && preset ? c.configId : null);
        Directory.CreateDirectory(dir);

        string json = BuildJson(runId, c, preset, scene);
        string path = Path.Combine(dir, "unity_experiment.json");
        // Multiple ML-Agents players share this run directory. Their startup records
        // can arrive at the same time, so wait briefly for the other writer to finish.
        const int maxAttempts = 40;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.WriteAllText(path, json, Encoding.UTF8);
                break;
            }
            catch (IOException error) when ((error.HResult & 0xffff) == 32 && attempt < maxAttempts - 1)
            {
                Thread.Sleep(50);
            }
        }
        recorded = true;
        Debug.Log($"[ExperimentConfig] provenance saved: {path}");
    }

    static string GetRecordDirectory(string runId, string configId)
    {
        string configuredResults = Environment.GetEnvironmentVariable("WAREHOUSE_RESULTS_DIR");
        if (!string.IsNullOrWhiteSpace(configuredResults))
        {
            if (!Path.IsPathRooted(configuredResults))
            {
                throw new InvalidOperationException(
                    $"WAREHOUSE_RESULTS_DIR must be an absolute path: {configuredResults}");
            }

            string resultsRoot = Path.GetFullPath(configuredResults);
            return string.IsNullOrEmpty(runId) ? resultsRoot : Path.Combine(resultsRoot, runId);
        }

#if UNITY_EDITOR
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return string.IsNullOrEmpty(runId)
            ? Path.Combine(projectRoot, "Logs")
            : IsSafeResultsGroup(configId)
                ? Path.Combine(projectRoot, "results", configId, runId)
                : Path.Combine(projectRoot, "results", runId);
#else
        throw new InvalidOperationException(
            "WAREHOUSE_RESULTS_DIR is required for a player build. Launch the build through tr.py so Unity and ML-Agents use the same absolute results directory.");
#endif
    }

    public static bool IsSafeResultsGroup(string configId)
    {
        if (string.IsNullOrEmpty(configId)) return false;
        foreach (char c in configId)
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                  (c >= '0' && c <= '9') || c == '_' || c == '-'))
                return false;
        return true;
    }

    static string GetRunId(WarehouseGenerator g)
    {
        string env = Environment.GetEnvironmentVariable("MLAGENTS_RUN_ID");
        if (!string.IsNullOrEmpty(env)) return env;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--run-id") return args[i + 1];
        return g != null ? g.experimentRunId : string.Empty;
    }

    static string GetTrainerSeed()
    {
        string seed = Environment.GetEnvironmentVariable("MLAGENTS_TRAINER_SEED");
        return string.IsNullOrWhiteSpace(seed) ? "(not provided to Unity)" : seed;
    }

    static string BuildJson(string runId, WarehouseExperimentConfig c, bool preset, string scene)
    {
        var instances = GetInstanceRecords();
        int total = 0;
        foreach (var instance in instances) total += instance.effectiveAgentCount;
        var provenance = new WarehouseExperimentProvenance
        {
            runId = runId ?? string.Empty,
            trainerSeed = Environment.GetEnvironmentVariable("MLAGENTS_TRAINER_SEED") ?? string.Empty,
            usePreset = preset,
            presetId = c != null ? c.configId : string.Empty,
            presetAssetName = c != null ? c.name : string.Empty,
            presetAssetGuid = GetConfigAssetGuid(c),
            presetContentHash = GetConfigContentHash(c),
            configFingerprintVersion = ConfigFingerprintVersion,
            environmentPresetId = c != null && c.environmentPreset != null ? c.environmentPreset.presetId : string.Empty,
            environmentPresetAssetName = c != null && c.environmentPreset != null ? c.environmentPreset.name : string.Empty,
            environmentPresetAssetGuid = c != null ? GetEnvironmentPresetAssetGuid(c.environmentPreset) : string.Empty,
            environmentPresetContentHash = c != null ? GetEnvironmentPresetContentHash(c.environmentPreset) : string.Empty,
            sceneName = scene ?? string.Empty,
            savedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
            environmentInstanceCount = instances.Length,
            totalAgentInstances = total,
            environmentInstances = instances
        };
        return JsonUtility.ToJson(provenance, true) + "\n";
    }
}
