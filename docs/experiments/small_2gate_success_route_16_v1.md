# 狭い2ゲート倉庫・16Agentでの成功経路分泌比較

確認日: 2026-11-16。

## 目的・条件

狭い倉庫で、毎ステップ分泌と完全搬送後だけの成功経路分泌を比較する。
差が出た場合も、成功経路方式では分泌時期、同一セルへの分泌回数、フェロモン報酬の
付与頻度が同時に変わるため、分泌時期単独の効果とは解釈しない。

- 毎ステップ: `STseparated_v6`、run ID `wh_middle2Gate_STseparated_v6_01` ～ `_03`。
  成功経路: `STseparated_successRoute_v2`、run ID
  `wh_middle2Gate_STseparated_successRoute_v2_01` ～ `_03`。
  Configアセットの公開フィールド差は名前、ID、`pheromoneDepositTiming` だけ。
- 両条件とも `Small_2Gate_12Shelves`、16Agent、SubtaskSeparated + Scalar、
  フェロモン報酬スケール0.0002、セル2m、周囲3×3セル観測、前方19方向観測。
  Presetは25×40m、4列×3棚、棚列間通路5m、同列の棚間隔4m、南北2ゲート幅12m。
  学習・推論時のPreset内容ハッシュは6runで一致。
- PPO 5000万step、trainer seed 1～3、`num_envs=2`、各Playerに6環境×16Agent。
  6件とも最終チェックポイントが5000万step以上で、学習記録の実効Agent数は16。
- 各最終ONNXを1環境×16Agent、決定的推論、trial seed 1～5、固定300シミュレーション秒で評価。
  6件の `test_experiment.json` は `AutoFromTrainingRecord`、Config・Preset内容ハッシュ一致を記録。
  全30試行が300秒の `simulation_duration_target` で終了した。
- 元データ: 上記各runの `configuration.yaml`、`unity_experiment.json`、
  `run_logs/training_status.json`、`test_experiment.json`、`logTest.csv`、`logTest_summary.csv`。
  `results/` はGit管理外。

## 観察された事実

各seed値は5試行平均、全体は15試行平均。Agent接触はペアイベント数。

| trainer seed | 毎ステップ 完了 | 成功経路 完了 | 成功経路−毎ステップ | 毎ステップ Agent接触 | 成功経路 Agent接触 |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 283.8 | 278.6 | -5.2 | 284.6 | 249.0 |
| 2 | 275.8 | 193.8 | -82.0 | 217.6 | 195.2 |
| 3 | 277.2 | 182.6 | -94.6 | 289.6 | 209.2 |
| **15試行平均** | **278.9** | **218.3** | **-60.6** | **263.9** | **217.8** |

成功経路方式の完了数は毎ステップ方式より21.7%少なく、同じtrainer/test seedの
15組中2組でのみ多かった。Agent接触の絶対数は少ないが、完了1件あたりでは
毎ステップ0.946件、成功経路0.998件。棚接触は15試行平均で917.6対1088.7件、
完了1件あたりでは3.29対4.99件。Agent非接触での完了は147.2対110.0件。

各試行終了時の `pheromone_trials/trial_XX/pheromone_routes/summary.csv` も集計した。
48枚のSubtaskSeparatedマップの値を試行ごとに合計し、15試行で平均すると、
毎ステップ方式28115.3、成功経路方式1145.9。各試行の最大セル値の平均は
789.8対2.74。一方、48枚の活性セル数を合計した試行平均は3421.7対3740.7で、
成功経路方式のほうが多い。活性セル数はマップ間の重複を含み、
判断時にAgentがその値を実際に観測した割合ではない。

## 解釈・未実施の検証

この狭い倉庫条件では、成功経路のみの分泌は搬送数を改善せず、seed 2・3では
大きく低下した。Agent接触の絶対数が少ないことは、搬送数も少ないため、
混雑回避の改善を示すとは言えない。棚接触/完了の増加と停滞の関係は未計測。
成功経路方式は最終マップの強度が大幅に低いが、PPOは各方式で別々に学習しており、
強度差だけから成績低下の原因とは断定できない。

旧 `Middle_2Gate_v2` からは倉庫幅、奥行き、ゲート幅、棚間隔なども変わっている。
旧環境との成績差を通路幅だけの効果とは解釈しない。また、このPresetでの
フェロモンなし（None）モデルは未比較のため、フェロモン自体の有効性も未確定。

次に判断時のフェロモン観測値、マップの非ゼロ率、棚付近の接触・停滞位置を確認する。
3×3から5×5観測への変更を試す場合は、同じPreset・報酬・seed集合で
観測範囲だけを変え、新しいONNXを学習する。

## 2026-12-14 学習seed 4～7の追加

蒸発率0.05の毎ステップ・完了時蓄積を各7学習seedに揃えるため、既存Configのまま各4本を追加した。
`tr_deposit_timing_seeds_04_07.txt` で学習seed 4～7、50M step、`num_envs=2` を設定した。
22:25 JSTにバックグラウンド起動し、1本目の毎ステップseed 4で `Small_2Gate_12Shelves` と学習時Configを確認した。
進捗ログは `results/deposit_timing_04_07_job/training.log`。追加分の推論と集計は学習完了後に行う。

## 2026-12-16 seed 4～7の学習完了確認とseed 8～10の開始

seed 4～7は12月15日20:33 JSTに全8本完了。いずれも50M stepに到達し、Unity用ONNXがある。
12月16日16:22 JSTに同じConfigと学習設定でseed 8～10を各方式3本、計6本開始した。
最初の毎ステップseed 8で小倉庫の適用とUnityプロセス2つの接続を確認した。
バッチ設定は `tr_deposit_timing_seeds_08_10.txt`。進捗は `results/deposit_timing_08_10_job/training.log`。

## 2026-12-18 seed 1～10の学習・推論の棚卸し

12月17日13:11 JSTにseed 8～10の学習バッチが完了した。各方式のseed 1～10について、
全20本の最終チェックポイントが50M以上に達し、run直下のONNXと `Assets/Models` のコピーがSHA-256で一致することを確認した。
評価CSVは両方式ともseed 1～3の各5試行のみ。両方式のseed 4～10、計14モデルの推論結果は未取得。
今回の作業では保存済みの学習・推論結果を確認した。

### 全20モデルの同一版での推論を開始

12月18日00:49 JST、Unity 2022.3.62f3の別作業コピーで `deposit_timing_eval_v1` を起動した。
両方式ともseed 1～10の最終ONNXを使い、1環境16体、障害物なし、読み取りオン、決定的推論で評価する。
推論seed 1～5を各300シミュレーション秒とし、計100試行。通過時蓄積を10本評価した後に完了時蓄積へ切り替える。
通過時蓄積seed 1で、学習時Configとの一致、`Small_2Gate_12Shelves`、16体、最初のモデルの推論開始を確認した。
生データと進捗ログは `results/deposit_timing_eval_v1/`。従来のseed 1～3の評価は元runに保存されている。
