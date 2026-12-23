using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;

/// <summary>
/// ML-Agents 倉庫移動ロボットエージェント
///
/// ■ タスクフロー:
///   1. 入口に荷物を持った状態でスポーン
///   2. 指定された棚まで移動 → 棚に近づくと自動で荷物を置く
///   3. 入口まで戻ればエピソード成功
///
/// ■ フェーズ:
///   DELIVERING = 荷物を棚へ運搬中
///   RETURNING  = 荷物を置いた後、入口へ帰還中
///
/// ■ BehaviorParameters 設定:
///   Behavior Name:       WarehouseRobot
///   Vector Observation:  65/83 (LegacyRay12) or 131/149 (FrontDynamic19)
///   Continuous Actions:  2
///   Discrete Branches:   なし (0)
/// </summary>
public class WarehouseRobotAgent : Agent
{
    public const int BaseObservationSize = 56;
    private const string ShelfReachedStat = "Warehouse/Task/ShelfReached";
    private const string CompletedTaskStat = "Warehouse/Task/Completed";
    private const string TimeoutStat = "Warehouse/Episode/Timeout";
    private const string FallStat = "Warehouse/Episode/Fall";
    private const string WallCollisionStat = "Warehouse/Collision/Wall";
    private const string ShelfCollisionStat = "Warehouse/Collision/Shelf";
    private const string AgentCollisionStat = "Warehouse/Collision/Agent";

    // ==========================================
    //  フェーズ定義
    // ==========================================
    public enum Phase
    {
        Delivering, // 荷物を棚へ運搬中
        Returning,  // 入口へ帰還中
    }

    // ==========================================
    //  Inspector 設定
    // ==========================================
    [Header("===== ロボット性能 =====")]
    [Tooltip("前後移動の加速度 (質量に依存しない)")]
    public float moveAccel = 20f;

    [Tooltip("最大速度 (m/s)")]
    public float maxSpeed = 5f;

    [Tooltip("回転速度 (度/秒)")]
    public float turnSpeed = 150f;

    [Tooltip("ロボットの質量")]
    public float robotMass = 10f;

    [Tooltip("移動時の抵抗 (大きいほど止まりやすい)")]
    public float robotDrag = 1f;

    [Tooltip("回転の抵抗")]
    public float robotAngularDrag = 5f;

    [Header("===== レイキャストセンサー =====")]
    [Tooltip("レイの最大検知距離")]
    public float rayDistance = 10f;

    [Tooltip("レイにノイズを加える割合 (0=なし, 0.05=5%)")]
    [Range(0f, 0.2f)]
    public float rayNoise = 0.02f;

    [Tooltip("LegacyRay12=従来の全周12方向、FrontDynamic19=前方19方向の幅付き検知と他Agentの相対速度。後退操作は引き続き可能です。")]
    public WarehouseRayObservationFormat rayObservationFormat = WarehouseRayObservationFormat.LegacyRay12;

    [Header("===== インタラクション =====")]
    [Tooltip("棚に荷物を置ける距離")]
    public float dropRange = 2.5f;

    [Tooltip("入口の判定距離")]
    public float exitRange = 2.5f;

    [Tooltip("棚の前後どちらからでもアクセスできる")]
    public bool allowBackAccess = false;

    [Header("===== 報酬設定 =====")]
    [Tooltip("棚に荷物を置いた時のボーナス")]
    public float rewardDropAtShelf = 1.0f;

    [Tooltip("入口から退出してタスク完了時のボーナス")]
    public float rewardExitComplete = 2.0f;

    [Tooltip("壁衝突時のペナルティ (1回)")]
    public float penaltyWallHit = -0.05f;

    [Tooltip("壁に押し付け続けた時の毎ステップペナルティ")]
    public float penaltyWallStay = -0.01f;

    [Tooltip("他のエージェントとの衝突ペナルティ (1回)")]
    public float penaltyAgentCollision = -0.03f;

    [Tooltip("他のエージェントに押し付け続けた時の毎ステップペナルティ")]
    public float penaltyAgentStay = -0.005f;

    [Tooltip("Agent接触時に両者を停止させるシミュレーション秒数 (0=従来の押し合いルール)")]
    [Min(0f)] public float agentContactStopSeconds = 0f;

    [Tooltip("毎ステップの時間経過ペナルティ")]
    public float penaltyTimeStep = -0.001f;

    [Tooltip("落下時のペナルティ")]
    public float penaltyFall = -1.0f;

    [Header("===== シェーピング報酬 (最短距離更新) =====")]
    [Tooltip("棚への最短距離を1m更新するごとの報酬")]
    public float shelfApproachReward = 0.01f;

    [Tooltip("出口への最短距離を1m更新するごとの報酬")]
    public float exitApproachReward = 0.01f;

    [Header("===== エピソード制限 =====")]
    [Tooltip("最大ステップ数 (0=無制限)。超えたらエピソード強制終了")]
    public int maxStepLimit = 5000;

    [Tooltip("タイムアウト時のペナルティ")]
    public float penaltyTimeout = -0.5f;

    [Header("===== ビジュアル荷物 =====")]
    public Color cargoColor = new Color(0.72f, 0.55f, 0.30f);
    [Range(0.2f, 0.8f)]
    public float cargoSizeRatio = 0.5f;

    [Header("===== 参照 (TrainingManagerが自動セット) =====")]
    public Transform targetShelfTransform;
    public WarehouseTrainingManager trainingManager;
    public WarehousePheromone pheromone;

    [HideInInspector]
    public Transform envRoot;
    [HideInInspector]
    public int completedCount = 0;
    [HideInInspector]
    public float totalMoveDistance = 0;
    [HideInInspector]
    public int crashToWall = 0;
    [HideInInspector]
    public int crashToShelf = 0;
    [HideInInspector]
    public int crashToAgent = 0;
    [HideInInspector] public int agentContactPairCount = 0;
    [HideInInspector] public int collisionFreeCompletedCount = 0;

    // ==========================================
    //  フェロモン用: 入口・出口インデックス
    //  TrainingManager.ResetEpisode / OnEpisodeBegin で設定される。
    //  WarehousePheromone.StepPheromone に渡し、
    //  「どの入口から → どの棚 → どの出口へ」のルートを強化する。
    // ==========================================
    [HideInInspector]
    public int spawnEntranceIndex = 0;  // スポーン入口インデックス (DELIVERING で使用)

    [HideInInspector]
    public int targetExitIndex = 0;     // 帰還出口インデックス (RETURNING で使用)

    // ==========================================
    //  内部変数
    // ==========================================
    private Rigidbody rb;
    private Vector3 lastPosition;
    private Vector3 lastPheromonePosition;
    private readonly Dictionary<int, Vector3> deliveringRoute = new Dictionary<int, Vector3>();
    private readonly Dictionary<int, Vector3> returningRoute = new Dictionary<int, Vector3>();
    private WarehousePheromoneObservationFormat pheromoneObservationFormat =
        WarehousePheromoneObservationFormat.LegacyScalar9;
    private Phase currentPhase;
    private GameObject cargoVisual;
    private Renderer robotRenderer;
    private Color originalRobotColor;
    private float episodeTimer;

    // レイキャストセンサー
    private WarehouseObservations raySensor;

    // 倉庫サイズ (正規化用)
    private float fieldWidth = 30f;
    private float fieldDepth = 40f;

    // 帰還フェーズのターゲット出口中心。Managerがない場合のフォールバックにも使う。
    private Vector3 targetExitPosition;

    // フェロモン: 荷物を置いた棚のインデックス (RETURNINGフェーズで使用)
    // CompleteDrop 時に GetShelfIndex で取得しておく
    private int lastDroppedShelfIndex = -1;

    // シェーピング報酬: エピソード中の最短距離記録
    private float bestDistToShelf = float.MaxValue;
    private float bestDistToExit = float.MaxValue;

    // A shelf can contain multiple colliders. Reference counts make one continuous
    // contact with that shelf a single evaluation event.
    private readonly Dictionary<ShelfUnit, int> activeShelfContacts =
        new Dictionary<ShelfUnit, int>();
    private readonly Dictionary<WarehouseRobotAgent, int> activeAgentContacts =
        new Dictionary<WarehouseRobotAgent, int>();
    private float safetyStopUntil;
    private bool agentContactThisEpisode;

    // ==========================================
    //  デバッグ用 公開プロパティ (HUDから参照)
    // ==========================================
    [HideInInspector] public float debugMoveInput;
    [HideInInspector] public float debugTurnInput;
    [HideInInspector] public float debugSpeed;
    [HideInInspector] public float debugAngularVelY;
    [HideInInspector] public float debugEpisodeTimer;
    [HideInInspector] public float debugCumulativeReward;
    [HideInInspector] public float debugStepReward;
    [HideInInspector] public int debugCompletedCount;
    [HideInInspector] public int debugStepCount;
    [HideInInspector] public float debugDistToShelf;
    [HideInInspector] public float debugAngleToShelf;
    [HideInInspector] public float debugDistToExit;
    [HideInInspector] public float debugAngleToExit;
    [HideInInspector] public Phase debugPhase;
    [HideInInspector] public bool debugIsPushingWall;
    [HideInInspector] public float[] debugRayData;

    // ==========================================
    //  初期化
    // ==========================================
    protected override void Awake()
    {
        if (pheromone == null)
        {
            if (trainingManager == null)
            {
                foreach (var candidate in transform.root.GetComponentsInChildren<WarehouseTrainingManager>(true))
                {
                    if (!candidate.robotAgents.Contains(this)) continue;
                    trainingManager = candidate;
                    break;
                }
            }
            if (trainingManager != null)
                pheromone = trainingManager.GetComponent<WarehousePheromone>();
        }
        if (pheromone != null)
            ConfigurePheromoneObservationFormat(pheromone.observationFormat);
        base.Awake();
    }

    public void ConfigurePheromoneObservationFormat(WarehousePheromoneObservationFormat format)
    {
        pheromoneObservationFormat = format;
        UpdateObservationSize();
    }

    public void ConfigureRayObservationFormat(WarehouseRayObservationFormat format)
    {
        rayObservationFormat = format;
        UpdateObservationSize();
    }

    void UpdateObservationSize()
    {
        var behavior = GetComponent<BehaviorParameters>();
        if (behavior != null)
            behavior.BrainParameters.VectorObservationSize = GetBaseObservationSize(rayObservationFormat) + PheromoneObservationSize;
    }

    public static int GetBaseObservationSize(WarehouseRayObservationFormat format) =>
        8 + (format == WarehouseRayObservationFormat.FrontDynamic19
            ? WarehouseObservations.FrontRayCount * WarehouseObservations.FrontObservationsPerRay
            : WarehouseObservations.LegacyRayCount * WarehouseObservations.LegacyObservationsPerRay);

    int PheromoneObservationSize =>
        pheromoneObservationFormat == WarehousePheromoneObservationFormat.VectorField27 ? 27 : 9;

    public override void Initialize()
    {
        rb = GetComponent<Rigidbody>();
        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.useGravity = true;
        rb.mass = robotMass;
        rb.drag = robotDrag;
        rb.angularDrag = robotAngularDrag;

        SetupSmoothCollider();

        var dr = GetComponent<Unity.MLAgents.DecisionRequester>();
        if (dr == null)
        {
            dr = gameObject.AddComponent<Unity.MLAgents.DecisionRequester>();
            dr.DecisionPeriod = 5;
        }

        robotRenderer = GetComponent<Renderer>();
        if (robotRenderer != null)
            originalRobotColor = robotRenderer.material.color;

        FindTrainingManager();

        if (trainingManager != null && trainingManager.warehouseGenerator != null)
        {
            fieldWidth = trainingManager.warehouseGenerator.warehouseWidth;
            fieldDepth = trainingManager.warehouseGenerator.warehouseDepth;
        }

        if (trainingManager != null && trainingManager.envRoot != null)
            envRoot = trainingManager.envRoot;
        else if (transform.parent != null)
            envRoot = transform.parent;
        else
            envRoot = transform;

        CreateCargoVisual();

        raySensor = new WarehouseObservations(this);
        lastPosition = transform.position;
        lastPheromonePosition = transform.position;
    }

    /// <summary>
    /// trainingManager が未設定なら、シーン内から自動検出する。
    /// 同じ envRoot 配下 → 親階層 → シーン全体の順に探索。
    /// </summary>
    void FindTrainingManager()
    {
        if (trainingManager != null && pheromone != null) return;

        if (trainingManager == null)
        {
            trainingManager = GetComponentInParent<WarehouseTrainingManager>();
            if (trainingManager == null)
            {
                var managers = FindObjectsOfType<WarehouseTrainingManager>();
                if (managers.Length == 1)
                    trainingManager = managers[0];
                else if (managers.Length > 1)
                {
                    float minDist = float.MaxValue;
                    foreach (var m in managers)
                    {
                        float d = Vector3.Distance(transform.position, m.transform.position);
                        if (d < minDist) { minDist = d; trainingManager = m; }
                    }
                }
            }
        }

        if (pheromone == null)
        {
            if (trainingManager != null)
                pheromone = trainingManager.GetComponent<WarehousePheromone>();

            if (pheromone == null)
                pheromone = FindObjectOfType<WarehousePheromone>();
        }
    }

    // ==========================================
    //  エピソード開始
    // ==========================================
    public override void OnEpisodeBegin()
    {
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        FindTrainingManager();

        currentPhase = Phase.Delivering;
        WarehouseCompletedRouteCoverage.Current?.Forget(this);
        deliveringRoute.Clear();
        returningRoute.Clear();
        ShowCargoVisual();

        if (trainingManager != null)
        {
            trainingManager.ResetEpisode(this);
            // ResetEpisode が spawnEntranceIndex をセットする
        }

        // Episode開始時に帰還対象ゲートを決める。
        // インデックスはフェロモンのタスク識別、中心座標はフォールバックに使う。
        if (trainingManager != null)
        {
            var (pos, idx) = trainingManager.GetRandomEntranceWithIndex();
            targetExitPosition = pos;
            targetExitIndex = idx;
        }
        else
        {
            targetExitPosition = GetFallbackExitPosition();
            targetExitIndex = 0;
        }

        // フェロモン用の棚インデックスをリセット
        lastDroppedShelfIndex = -1;

        episodeTimer = 0f;
        stuckTimer = 0f;
        isTouchingWall = false;
        isPushingIntoWall = false;
        isPushingIntoAgent = false;
        activeShelfContacts.Clear();
        ClearAgentContacts();
        safetyStopUntil = 0f;
        agentContactThisEpisode = false;
        bestDistToShelf = float.MaxValue;
        bestDistToExit = float.MaxValue;
        // Episode resets teleport the robot; that teleport is not traveled distance.
        lastPosition = transform.position;
        lastPheromonePosition = transform.position;
    }

    /// <summary>Clears counters measured across one evaluation trial.</summary>
    public void ResetEvaluationMetrics()
    {
        completedCount = 0;
        crashToWall = 0;
        crashToShelf = 0;
        crashToAgent = 0;
        agentContactPairCount = 0;
        collisionFreeCompletedCount = 0;
        activeShelfContacts.Clear();
        ClearAgentContacts();
        safetyStopUntil = 0f;
        agentContactThisEpisode = false;
        totalMoveDistance = 0f;
        lastPosition = transform.position;
        lastPheromonePosition = transform.position;
    }

    /// <summary>
    /// TrainingManager の LateInit 完了後に呼ばれる。
    /// 荷物ビジュアルとフェーズを正しい状態に強制リフレッシュする。
    /// </summary>
    public void ForceRefreshVisual()
    {
        currentPhase = Phase.Delivering;
        ShowCargoVisual();
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        if (WarehousePerformance.IsEnabled(p => p.DebugLog))
            Debug.Log("[Robot] 初回配置完了 — 入口に荷物を持ってスタンバイ");
    }

    // ==========================================
    //  観測値の収集
    //  基本観測 8 + 障害物観測 48/114 + フェロモン 9/27 = 合計 65/83 または 131/149
    // ==========================================
    public override void CollectObservations(VectorSensor sensor)
    {
        // === A. 基本観測 (8) ===

        Vector3 localVel = transform.InverseTransformDirection(rb.velocity);
        sensor.AddObservation(localVel.z / maxSpeed);                       // [0] 前後速度
        sensor.AddObservation(localVel.x / maxSpeed);                       // [1] 左右速度

        float angVelY = rb.angularVelocity.y;
        sensor.AddObservation(angVelY / (turnSpeed * Mathf.Deg2Rad));       // [2] 正規化角速度

        sensor.AddObservation(currentPhase == Phase.Delivering ? 0f : 1f);  // [3] フェーズ

        if (targetShelfTransform != null)
        {
            var shelf = targetShelfTransform.GetComponent<ShelfUnit>();
            Vector3 targetPos = shelf != null
                ? GetShelfFrontPosition(shelf)
                : targetShelfTransform.position;
            AddPolarObservation(sensor, targetPos);                         // [4] 距離, [5] 角度
        }
        else
        {
            sensor.AddObservation(1f);
            sensor.AddObservation(0f);
        }

        AddPolarObservation(sensor, GetExitGoalPoint());                    // [6] 距離, [7] 角度

        // === B. レイキャストセンサー (12本 × 4 = 48) ===
        raySensor.CollectRayObservations(sensor);

        bool isDelivering = (currentPhase == Phase.Delivering);
        int sIdx;
        if (isDelivering)
        {
            var shelf = targetShelfTransform != null
                ? targetShelfTransform.GetComponent<ShelfUnit>() : null;
            sIdx = (shelf != null) ? pheromone.GetShelfIndex(shelf) : -1;
        }
        else
        {
            sIdx = lastDroppedShelfIndex;
        }

        // Debug.Log($"[Obs] pheromone={pheromone != null}, sIdx={sIdx}, initialized={pheromone?.IsInitialized}");

        if (pheromone != null && sIdx >= 0)
        {
            float[] pheroObservation = pheromone.GetPheromoneObservationList(
                transform.position,
                isDelivering,
                spawnEntranceIndex,
                sIdx,
                targetExitIndex,
                transform);

            foreach (float value in pheroObservation)
                sensor.AddObservation(value);
        }
        else
        {
            // Keep the configured observation shape even when no active map is available.
            for (int i = 0; i < PheromoneObservationSize; i++)
                sensor.AddObservation(0f);
        }
    }

    void AddPolarObservation(VectorSensor sensor, Vector3 targetWorldPos)
    {
        Vector3 toTarget = targetWorldPos - transform.position;
        toTarget.y = 0f;

        float diagonal = Mathf.Sqrt(fieldWidth * fieldWidth + fieldDepth * fieldDepth);
        float dist = toTarget.magnitude;
        sensor.AddObservation(Mathf.Clamp01(dist / diagonal));

        Vector3 forward = transform.forward;
        forward.y = 0f;
        float angle = Vector3.SignedAngle(forward, toTarget, Vector3.up);
        sensor.AddObservation(angle / 180f);
    }

    // ==========================================
    //  行動
    // ==========================================
    public override void OnActionReceived(ActionBuffers actions)
    {
        episodeTimer += Time.fixedDeltaTime;

        bool pheromoneIsDelivering = currentPhase == Phase.Delivering;
        int pheromoneShelfIndex = lastDroppedShelfIndex;
        if (pheromoneIsDelivering && pheromone != null && targetShelfTransform != null)
        {
            var shelf = targetShelfTransform.GetComponent<ShelfUnit>();
            pheromoneShelfIndex = shelf != null ? pheromone.GetShelfIndex(shelf) : -1;
        }
        Vector3 pheromoneMovement = transform.position - lastPheromonePosition;
        lastPheromonePosition = transform.position;

        bool safetyStopped = Time.fixedTime < safetyStopUntil;
        float moveInput = safetyStopped ? 0f : Mathf.Clamp(actions.ContinuousActions[0], -1f, 1f);
        float turnInput = safetyStopped ? 0f : Mathf.Clamp(actions.ContinuousActions[1], -1f, 1f);

        transform.Rotate(0f, turnInput * turnSpeed * Time.fixedDeltaTime, 0f);

        Vector3 force = transform.forward * moveInput * moveAccel;
        rb.AddForce(force, ForceMode.Acceleration);

        Vector3 vel = rb.velocity;
        Vector3 hVel = new Vector3(vel.x, 0f, vel.z);
        if (hVel.magnitude > maxSpeed)
        {
            hVel = hVel.normalized * maxSpeed;
            rb.velocity = new Vector3(hVel.x, vel.y, hVel.z);
        }

        if (!safetyStopped) CheckAndResolveStuck(moveInput);
        else stuckTimer = 0f;

        WarehouseCompletedRouteCoverage.Current?.Visit(this, pheromone, pheromoneIsDelivering, transform.position);
        if (pheromone != null && pheromone.depositTiming == WarehousePheromoneDepositTiming.OnTaskCompleted &&
            pheromone.CanDepositPheromone && pheromoneShelfIndex >= 0)
            RecordSuccessfulRouteCandidate(pheromoneIsDelivering, pheromoneShelfIndex, pheromoneMovement);

        // Passive EveryStep recording uses the pre-transition position/task. Exit
        // completion below may reset the Agent and teleport it to a new entrance.
        if (pheromone != null && pheromone.IsRecordingOnly &&
            pheromone.depositTiming == WarehousePheromoneDepositTiming.EveryStep && pheromoneShelfIndex >= 0)
            pheromone.StepPheromone(transform.position, pheromoneMovement, pheromoneIsDelivering,
                spawnEntranceIndex, pheromoneShelfIndex, targetExitIndex);

        if (currentPhase == Phase.Delivering)
            CheckAutoDropAtShelf();
        else if (currentPhase == Phase.Returning)
            CheckExitReached();

        AddReward(penaltyTimeStep);

        if (isPushingIntoWall)
        {
            AddReward(penaltyWallStay);
            isPushingIntoWall = false;
        }

        if (isPushingIntoAgent && agentContactStopSeconds <= 0f && !safetyStopped)
        {
            AddReward(penaltyAgentStay);
        }
        isPushingIntoAgent = false;

        AddShapingReward();

        // ==========================================
        //  即時分泌方式のフェロモン報酬
        //
        //  DELIVERING: (入口 → 棚) マップに分泌
        //  RETURNING : (棚 → 出口) マップに分泌
        //
        //  棚インデックスは:
        //   - DELIVERING: targetShelfTransform から毎回取得
        //   - RETURNING : CompleteDrop 時に保存した lastDroppedShelfIndex を使用
        // ==========================================
        if (pheromone != null && !pheromone.IsRecordingOnly &&
            pheromone.depositTiming == WarehousePheromoneDepositTiming.EveryStep)
        {
            if (pheromoneShelfIndex >= 0)
            {
                float pheroReward = pheromone.StepPheromone(
                    transform.position,
                    pheromoneMovement,
                    pheromoneIsDelivering,
                    spawnEntranceIndex,   // DELIVERING で使用
                    pheromoneShelfIndex,
                    targetExitIndex);     // RETURNING  で使用

                AddReward(pheroReward);
            }
        }

        // 落下検知
        if (transform.position.y < GetEnvGroundY() - 1f)
        {
            Debug.LogWarning("[Robot] Fell off the platform! Resetting episode.");
            AddReward(penaltyFall);
            RecordEvent(FallStat);
            EndEpisode();
            return;
        }

        // ステップ数制限
        if (maxStepLimit > 0 && StepCount >= maxStepLimit)
        {
            if (WarehousePerformance.IsEnabled(p => p.DebugLog))
                Debug.Log($"[Robot] Step limit reached ({maxStepLimit}). Resetting episode.");
            AddReward(penaltyTimeout);
            RecordEvent(TimeoutStat);
            EndEpisode();
            return;
        }

        if (WarehousePerformance.IsEnabled(p => p.HUD))
            UpdateDebugData(moveInput, turnInput);
    }

    void RecordSuccessfulRouteCandidate(bool isDelivering, int shelfIndex, Vector3 movement)
    {
        int cellIndex = pheromone.GetCellIndex(transform.position);
        if (cellIndex < 0) return;

        Dictionary<int, Vector3> route = isDelivering ? deliveringRoute : returningRoute;
        if (!route.TryGetValue(cellIndex, out Vector3 previousMovement))
        {
            route.Add(cellIndex, movement);
            AddReward(pheromone.GetFirstVisitReward(cellIndex, isDelivering,
                spawnEntranceIndex, shelfIndex, targetExitIndex));
        }
        else if (pheromone.pheromoneContent == WarehousePheromoneContent.Directional &&
                 previousMovement.sqrMagnitude < pheromone.directionalMovementThreshold * pheromone.directionalMovementThreshold &&
                 movement.sqrMagnitude >= pheromone.directionalMovementThreshold * pheromone.directionalMovementThreshold)
        {
            route[cellIndex] = movement;
        }
    }

    void FixedUpdate()
    {
        if (rb != null && Time.fixedTime < safetyStopUntil)
        {
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
        }
        float moveDistance = Vector3.Distance(lastPosition, transform.position);
        totalMoveDistance += moveDistance;
        lastPosition = transform.position;
    }

    void UpdateDebugData(float moveInput, float turnInput)
    {
        debugMoveInput = moveInput;
        debugTurnInput = turnInput;

        Vector3 hVel = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
        debugSpeed = hVel.magnitude;
        debugAngularVelY = rb.angularVelocity.y;
        debugEpisodeTimer = episodeTimer;
        debugCumulativeReward = GetCumulativeReward();
        debugCompletedCount = completedCount;
        debugStepCount = StepCount;
        debugPhase = currentPhase;
        debugIsPushingWall = isPushingIntoWall || isTouchingWall || isPushingIntoAgent;

        if (targetShelfTransform != null)
        {
            var shelf = targetShelfTransform.GetComponent<ShelfUnit>();
            Vector3 shelfTarget = shelf != null
                ? GetShelfFrontPosition(shelf)
                : targetShelfTransform.position;
            debugDistToShelf = HorizontalDistance(transform.position, shelfTarget);
            debugAngleToShelf = SignedAngleTo(shelfTarget);
        }
        else
        {
            debugDistToShelf = -1f;
            debugAngleToShelf = 0f;
        }

        Vector3 exitGoalPoint = GetExitGoalPoint();
        debugDistToExit = HorizontalDistance(transform.position, exitGoalPoint);
        debugAngleToExit = SignedAngleTo(exitGoalPoint);

        if (raySensor != null)
            debugRayData = raySensor.CollectRayObservationsArray();
    }

    float SignedAngleTo(Vector3 targetWorldPos)
    {
        Vector3 toTarget = targetWorldPos - transform.position;
        toTarget.y = 0f;
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        return Vector3.SignedAngle(fwd, toTarget, Vector3.up);
    }

    // ==========================================
    //  ヒューリスティック (WASD / 矢印キーのみ)
    // ==========================================
    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var continuous = actionsOut.ContinuousActions;
        continuous[0] = Input.GetAxis("Vertical");
        continuous[1] = Input.GetAxis("Horizontal");
    }

    // ==========================================
    //  棚の前面に来たら自動で荷物を置く
    // ==========================================
    void CheckAutoDropAtShelf()
    {
        if (targetShelfTransform == null) return;

        var shelf = targetShelfTransform.GetComponent<ShelfUnit>();
        if (shelf == null)
        {
            float d = HorizontalDistance(transform.position, targetShelfTransform.position);
            if (d <= dropRange) CompleteDrop(shelf);
            return;
        }

        if (!IsInFrontOfShelf(shelf)) return;

        CompleteDrop(shelf);
    }

    bool IsInFrontOfShelf(ShelfUnit shelf)
    {
        Vector3 shelfPos = shelf.transform.position;
        Vector3 robotPos = transform.position;
        float d = shelf.depth;
        float w = shelf.width;
        float margin = 0.5f;

        float zMin = shelfPos.z - margin;
        float zMax = shelfPos.z + w + margin;
        if (robotPos.z < zMin || robotPos.z > zMax) return false;

        if (CheckFrontAccess(shelfPos, robotPos, d, shelf.sideIndex)) return true;

        if (allowBackAccess)
        {
            int backSide = shelf.sideIndex == 0 ? 1 : 0;
            if (CheckFrontAccess(shelfPos, robotPos, d, backSide)) return true;
        }

        return false;
    }

    bool CheckFrontAccess(Vector3 shelfPos, Vector3 robotPos, float depth, int side)
    {
        if (side == 0)
        {
            float frontX = shelfPos.x;
            float distToFront = frontX - robotPos.x;
            return distToFront > -0.3f && distToFront < dropRange;
        }
        else
        {
            float frontX = shelfPos.x + depth;
            float distToFront = robotPos.x - frontX;
            return distToFront > -0.3f && distToFront < dropRange;
        }
    }

    /// <summary>
    /// 荷物を棚に置く共通処理
    /// </summary>
    void CompleteDrop(ShelfUnit shelf)
    {
        currentPhase = Phase.Returning;
        HideCargoVisual();
        AddReward(rewardDropAtShelf);
        RecordEvent(ShelfReachedStat);

        bestDistToExit = float.MaxValue;

        if (shelf != null)
            shelf.AddCrate(0, 10f);

        // ==========================================
        //  フェロモン用: 棚インデックスを保存
        //  RETURNINGフェーズで pheromone.StepPheromone に渡すために
        //  ここで取得しておく (targetShelfTransform は帰還中でも参照可だが
        //  明示的に保持することでコード意図を明確にする)
        // ==========================================
        lastDroppedShelfIndex = (pheromone != null && shelf != null)
            ? pheromone.GetShelfIndex(shelf) : -1;

        // 出口はスポーン時に決めたものをそのまま使う。
        // これにより「入口 -> 棚 -> 出口」の完全ルートを一貫して学習できる。
        Vector3 exitGoalPoint = GetExitGoalPoint();
        if (trainingManager != null)
            trainingManager.OnCargoDropped(this, exitGoalPoint);

        if (WarehousePerformance.IsEnabled(p => p.DebugLog))
            Debug.Log($"[Robot] Auto-drop at shelf front! -> Returning to exit " +
                      $"({exitGoalPoint.x:F1}, {exitGoalPoint.z:F1}) idx={targetExitIndex}");
    }

    // ==========================================
    //  入口到達チェック (帰還フェーズ)
    // ==========================================
    void CheckExitReached()
    {
        float dist = DistanceToExitGoal();

        if (dist <= exitRange)
        {
            WarehouseCompletedRouteCoverage.Current?.Complete(this, pheromone,
                spawnEntranceIndex, lastDroppedShelfIndex, targetExitIndex);
            if (pheromone != null && pheromone.depositTiming == WarehousePheromoneDepositTiming.OnTaskCompleted)
                pheromone.DepositCompletedRoute(deliveringRoute, returningRoute,
                    spawnEntranceIndex, lastDroppedShelfIndex, targetExitIndex);
            completedCount++;
            if (!agentContactThisEpisode) collisionFreeCompletedCount++;
            AddReward(rewardExitComplete);
            RecordEvent(CompletedTaskStat);
            if (WarehousePerformance.IsEnabled(p => p.DebugLog))
                Debug.Log($"[Robot] 入口から退出! タスク完了! (累計:{completedCount})");
            EndEpisode();
        }
    }

    static void RecordEvent(string statName)
    {
        Academy.Instance.StatsRecorder.Add(statName, 1f, StatAggregationMethod.Sum);
    }

    // ==========================================
    //  シェーピング報酬 (最短距離更新)
    // ==========================================
    void AddShapingReward()
    {
        if (currentPhase == Phase.Delivering)
        {
            if (targetShelfTransform != null && shelfApproachReward > 0f)
            {
                var shelf = targetShelfTransform.GetComponent<ShelfUnit>();
                float dist = shelf != null
                    ? DistanceToShelfFront(shelf)
                    : HorizontalDistance(transform.position, targetShelfTransform.position);

                if (dist < bestDistToShelf)
                {
                    float improvement = bestDistToShelf == float.MaxValue
                        ? 0f
                        : bestDistToShelf - dist;
                    bestDistToShelf = dist;
                    AddReward(improvement * shelfApproachReward);
                }
            }
        }
        else
        {
            if (exitApproachReward > 0f)
            {
                float dist = DistanceToExitGoal();

                if (dist < bestDistToExit)
                {
                    float improvement = bestDistToExit == float.MaxValue
                        ? 0f
                        : bestDistToExit - dist;
                    bestDistToExit = dist;
                    AddReward(improvement * exitApproachReward);
                }
            }
        }
    }

    Vector3 GetFallbackExitPosition()
    {
        Vector3 localExit = new Vector3(-1.5f, transform.position.y - GetEnvGroundY(), fieldDepth / 2f);
        return envRoot != null ? envRoot.TransformPoint(localExit) : localExit;
    }

    Vector3 GetExitGoalPoint()
    {
        if (trainingManager != null &&
            trainingManager.TryGetClosestPointOnEntranceSegment(
                targetExitIndex, transform.position, out Vector3 closestPoint))
        {
            return closestPoint;
        }

        return targetExitPosition;
    }

    float DistanceToExitGoal()
    {
        return HorizontalDistance(transform.position, GetExitGoalPoint());
    }

    float GetEnvGroundY()
    {
        return envRoot != null ? envRoot.position.y : 0f;
    }

    float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ==========================================
    //  棚のアクセス面の座標計算
    // ==========================================
    Vector3 GetShelfFrontPosition(ShelfUnit shelf)
    {
        Vector3 shelfPos = shelf.transform.position;
        float centerZ = shelfPos.z + shelf.width / 2f;
        float frontOffset = 1.0f;

        Vector3 frontPos = shelf.sideIndex == 0
            ? new Vector3(shelfPos.x - frontOffset, transform.position.y, centerZ)
            : new Vector3(shelfPos.x + shelf.depth + frontOffset, transform.position.y, centerZ);

        if (!allowBackAccess) return frontPos;

        Vector3 backPos = shelf.sideIndex == 0
            ? new Vector3(shelfPos.x + shelf.depth + frontOffset, transform.position.y, centerZ)
            : new Vector3(shelfPos.x - frontOffset, transform.position.y, centerZ);

        float distFront = HorizontalDistance(transform.position, frontPos);
        float distBack = HorizontalDistance(transform.position, backPos);
        return distFront <= distBack ? frontPos : backPos;
    }

    float DistanceToShelfFront(ShelfUnit shelf)
    {
        Vector3 frontPos = GetShelfFrontPosition(shelf);
        return HorizontalDistance(transform.position, frontPos);
    }

    // ==========================================
    //  引っかかり防止: Collider設定
    // ==========================================
    void SetupSmoothCollider()
    {
        foreach (var col in GetComponents<Collider>())
            Destroy(col);

        var capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.direction = 1;

        Vector3 s = transform.localScale;
        float worldRadius = Mathf.Max(s.x, s.z) * 0.5f;
        float worldHeight = s.y;

        capsule.radius = worldRadius / Mathf.Max(s.x, s.z);
        capsule.height = worldHeight / s.y;
        capsule.center = new Vector3(0f, 0.05f, 0f);

        var pm = new PhysicMaterial("RobotSmooth");
        pm.dynamicFriction = 0.05f;
        pm.staticFriction = 0.05f;
        pm.bounciness = 0f;
        pm.frictionCombine = PhysicMaterialCombine.Minimum;
        pm.bounceCombine = PhysicMaterialCombine.Minimum;
        capsule.material = pm;

        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    // ==========================================
    //  スタック検知 & 脱出
    // ==========================================
    private float stuckTimer = 0f;
    private const float STUCK_SPEED_THRESHOLD = 0.15f;
    private const float STUCK_TIME_LIMIT = 0.8f;
    private const float STUCK_NUDGE_FORCE = 8f;

    void CheckAndResolveStuck(float moveInput)
    {
        Vector3 hVel = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
        bool tryingToMove = Mathf.Abs(moveInput) > 0.1f;
        bool barelyMoving = hVel.magnitude < STUCK_SPEED_THRESHOLD;

        if (tryingToMove && barelyMoving)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer > STUCK_TIME_LIMIT)
            {
                Vector3 nudge = transform.right * (Random.value > 0.5f ? 1f : -1f) * STUCK_NUDGE_FORCE;
                rb.AddForce(nudge, ForceMode.Acceleration);
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    // ==========================================
    //  衝突
    // ==========================================
    private bool isTouchingWall = false;
    private bool isPushingIntoWall = false;
    private bool isPushingIntoAgent = false;

    void OnCollisionEnter(Collision collision)
    {
        ShelfUnit shelf = FindShelfUnit(collision.gameObject);
        if (shelf != null)
        {
            if (RegisterShelfContact(shelf) && ShouldCountShelfCollision(shelf))
            {
                crashToShelf++;
                RecordEvent(ShelfCollisionStat);
            }
            return;
        }

        string n = collision.gameObject.name;
        if (IsWallObject(n))
        {
            AddReward(penaltyWallHit);
            crashToWall++;
            RecordEvent(WallCollisionStat);
        }
        else if (GetOtherAgent(collision.gameObject) is WarehouseRobotAgent other)
        {
            // Both bodies receive callbacks; one stable owner counts the pair and penalizes both.
            if (GetInstanceID() < other.GetInstanceID()) RegisterAgentContact(other);
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (FindShelfUnit(collision.gameObject) != null)
            return;

        if (collision.contactCount == 0) return;

        Vector3 normal = collision.contacts[0].normal;
        normal.y = 0f;
        if (normal.magnitude < 0.01f) return;
        normal.Normalize();

        Vector3 vel = rb.velocity;
        Vector3 hVel = new Vector3(vel.x, 0f, vel.z);
        float normalComponent = Vector3.Dot(hVel, normal);

        string n = collision.gameObject.name;
        if (IsWallObject(n))
        {
            isTouchingWall = true;

            if (normalComponent < -0.1f)
            {
                isPushingIntoWall = true;
                hVel -= normal * normalComponent;
                rb.velocity = new Vector3(hVel.x, vel.y, hVel.z);
            }
            return;
        }

        WarehouseRobotAgent other = GetOtherAgent(collision.gameObject);
        if (other != null)
        {
            // An episode reset can clear contact state while colliders still overlap.
            if (GetInstanceID() < other.GetInstanceID()) EnsureAgentContact(other);
            if (agentContactStopSeconds <= 0f && Time.fixedTime >= safetyStopUntil && normalComponent < -0.1f)
                isPushingIntoAgent = true;
        }
    }

    void OnCollisionExit(Collision collision)
    {
        ShelfUnit shelf = FindShelfUnit(collision.gameObject);
        if (shelf != null)
        {
            UnregisterShelfContact(shelf);
            return;
        }

        string n = collision.gameObject.name;
        if (IsWallObject(n))
        {
            isTouchingWall = false;
            isPushingIntoWall = false;
        }
        else if (GetOtherAgent(collision.gameObject) is WarehouseRobotAgent other)
        {
            isPushingIntoAgent = false;
            if (GetInstanceID() < other.GetInstanceID()) UnregisterAgentContact(other);
        }
    }

    bool IsWallObject(string name)
    {
        return name.StartsWith("Wall") || name.StartsWith("Pillar") ||
               name.StartsWith("Guard") || name.StartsWith("Post") ||
               name.StartsWith("Rack");
    }

    ShelfUnit FindShelfUnit(GameObject go)
    {
        if (go == null) return null;
        ShelfUnit shelf = go.GetComponent<ShelfUnit>();
        return shelf != null ? shelf : go.GetComponentInParent<ShelfUnit>();
    }

    bool ShouldCountShelfCollision(ShelfUnit shelf)
    {
        if (shelf == null) return false;
        if (currentPhase != Phase.Delivering) return true;

        ShelfUnit targetShelf = targetShelfTransform != null
            ? targetShelfTransform.GetComponent<ShelfUnit>() ??
              targetShelfTransform.GetComponentInParent<ShelfUnit>()
            : null;
        return targetShelf != shelf;
    }

    bool RegisterShelfContact(ShelfUnit shelf)
    {
        if (activeShelfContacts.TryGetValue(shelf, out int count))
        {
            activeShelfContacts[shelf] = count + 1;
            return false;
        }

        activeShelfContacts.Add(shelf, 1);
        return true;
    }

    void UnregisterShelfContact(ShelfUnit shelf)
    {
        if (!activeShelfContacts.TryGetValue(shelf, out int count)) return;

        if (count <= 1)
            activeShelfContacts.Remove(shelf);
        else
            activeShelfContacts[shelf] = count - 1;
    }

    WarehouseRobotAgent GetOtherAgent(GameObject go)
    {
        if (go == gameObject) return null;
        var otherAgent = go.GetComponent<WarehouseRobotAgent>();
        if (otherAgent != null && otherAgent != this) return otherAgent;
        var parentAgent = go.GetComponentInParent<WarehouseRobotAgent>();
        return parentAgent != this ? parentAgent : null;
    }

    void RegisterAgentContact(WarehouseRobotAgent other)
    {
        if (activeAgentContacts.TryGetValue(other, out int count))
        {
            activeAgentContacts[other] = count + 1;
            return;
        }
        activeAgentContacts.Add(other, 1);
        CountAgentContact(other);
    }

    void EnsureAgentContact(WarehouseRobotAgent other)
    {
        if (!activeAgentContacts.ContainsKey(other)) RegisterAgentContact(other);
    }

    void CountAgentContact(WarehouseRobotAgent other)
    {
        crashToAgent++;
        other.crashToAgent++;
        agentContactPairCount++;
        agentContactThisEpisode = true;
        other.agentContactThisEpisode = true;
        AddReward(penaltyAgentCollision);
        other.AddReward(other.penaltyAgentCollision);
        RecordEvent(AgentCollisionStat);

        float stopSeconds = Mathf.Max(agentContactStopSeconds, other.agentContactStopSeconds);
        if (stopSeconds <= 0f) return;
        float until = Time.fixedTime + stopSeconds;
        safetyStopUntil = Mathf.Max(safetyStopUntil, until);
        other.safetyStopUntil = Mathf.Max(other.safetyStopUntil, until);
        StopHorizontalMotion();
        other.StopHorizontalMotion();
    }

    void StopHorizontalMotion()
    {
        if (rb == null) return;
        rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
        rb.angularVelocity = Vector3.zero;
    }

    void UnregisterAgentContact(WarehouseRobotAgent other)
    {
        if (!activeAgentContacts.TryGetValue(other, out int count)) return;
        if (count <= 1) activeAgentContacts.Remove(other);
        else activeAgentContacts[other] = count - 1;
    }

    void ClearAgentContacts()
    {
        activeAgentContacts.Clear();
        if (trainingManager == null) return;
        foreach (WarehouseRobotAgent agent in trainingManager.robotAgents)
            if (agent != null && agent != this) agent.activeAgentContacts.Remove(this);
    }

    // ==========================================
    //  荷物ビジュアル
    // ==========================================
    void CreateCargoVisual()
    {
        if (!WarehousePerformance.IsEnabled(p => p.CargoVisual)) return;
        if (cargoVisual != null) return;

        cargoVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cargoVisual.name = "CargoVisual";
        cargoVisual.transform.SetParent(transform, false);

        Vector3 rs = transform.localScale;
        float sz = Mathf.Min(rs.x, rs.z) * cargoSizeRatio;
        float h = rs.y * cargoSizeRatio * 0.8f;

        cargoVisual.transform.localScale = new Vector3(sz / rs.x, h / rs.y, sz / rs.z);
        cargoVisual.transform.localPosition = new Vector3(0f, 0.5f + (h / rs.y) * 0.5f + 0.05f, 0f);

        var rend = cargoVisual.GetComponent<Renderer>();
        rend.material = new Material(Shader.Find("Standard"));
        rend.material.color = cargoColor;

        var c = cargoVisual.GetComponent<Collider>();
        if (c != null) Destroy(c);

        cargoVisual.SetActive(false);
    }

    void ShowCargoVisual()
    {
        if (cargoVisual != null) cargoVisual.SetActive(true);
        if (!WarehousePerformance.IsEnabled(p => p.CargoVisual)) return;
        if (robotRenderer != null)
            robotRenderer.material.color = new Color(
                originalRobotColor.r * 0.8f,
                originalRobotColor.g * 1.1f,
                originalRobotColor.b * 0.8f);
    }

    void HideCargoVisual()
    {
        if (cargoVisual != null) cargoVisual.SetActive(false);
        if (!WarehousePerformance.IsEnabled(p => p.CargoVisual)) return;
        if (robotRenderer != null)
            robotRenderer.material.color = originalRobotColor;
    }

    // ==========================================
    //  公開プロパティ
    // ==========================================
    public Phase CurrentPhase => currentPhase;
    public bool IsCarrying => currentPhase == Phase.Delivering;
    public int CompletedCount => completedCount;

    public void SetFieldSize(float w, float d)
    {
        fieldWidth = w;
        fieldDepth = d;
    }
}
