using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

/// <summary>
/// Evaluation coroutines, task state and jagged maps cannot survive a script reload.
/// Stop the evaluation rather than resume with missing state or save invalid results.
/// </summary>
[InitializeOnLoad]
public static class WarehouseTestScriptReloadGuard
{
    const string InterruptedKey = "MLWarehouse.TestInterruptedByScriptReload";
    const string Message = "[ModelTestRunner] 推論中にC#が再読み込みされたため、テストを停止しました。" +
        "現在の試行は未完了です。コンパイル完了後にPlayし直してください。" +
        "学習曲線テストでは完了済みモデルを再利用し、未完了モデルを試行1から再実行します。";

    static WarehouseTestScriptReloadGuard()
    {
        AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static bool HasActiveTest()
    {
        foreach (var runner in Object.FindObjectsOfType<WarehouseModelTestRunner>())
            if (runner.isActiveAndEnabled && runner.isTestMode)
                return true;
        return false;
    }

    static void BeforeReload()
    {
        if (!EditorApplication.isPlaying || !HasActiveTest()) return;
        SessionState.SetBool(InterruptedKey, true);
        StopTest(true);
    }

    [DidReloadScripts]
    static void AfterReload()
    {
        bool interrupted = SessionState.GetBool(InterruptedKey, false);
        SessionState.EraseBool(InterruptedKey);
        if (!EditorApplication.isPlaying || !HasActiveTest()) return;

        // Also catches a reload that installed this guard for the first time.
        bool lostMaps = false;
        foreach (var phero in Object.FindObjectsOfType<WarehousePheromone>())
            lostMaps |= phero.IsInitialized && !phero.HasRuntimeMaps;
        if (interrupted || lostMaps)
            StopTest(!interrupted);
    }

    static void StopTest(bool log)
    {
        // isPlaying=false is deferred; pause immediately so no Agent steps occur
        // between the request and Unity actually leaving Play Mode.
        EditorApplication.isPaused = true;
        if (log) Debug.LogWarning(Message);
        EditorApplication.isPlaying = false;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        SessionState.EraseBool(InterruptedKey);
        EditorApplication.isPaused = false;
    }
}
