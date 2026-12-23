# 研究状況: ML-Warehouse

最終確認日: 2026-12-23

2026-12-23、通常の推論ランナーにONNX検索欄を追加した。Config IDやrun名で絞り込み、チェックした最終モデルを一括で `Models` に設定できる。登録数の表示と `Set Models and Play` を追加した。[操作手順](EXPERIMENT_WORKFLOW.md#5-2-テストランナーを設定する)

12月22日19:17 JST、50Mの各3モデルを対象とした、なし・通過時・完了時のセル通過率の27試行が完了。全48区間の集計と掲載候補図を作った。
入口2→棚12の1搬送あたりの異なる通過セル数はなし33.5、通過時12.1、完了時13.3だった。[図候補](docs/images/route_coverage_v1/README.md)

12月22日、蒸発率0.05の各10本を集計。50M付近の平均搬送数は通過時263.84、完了時247.54件／300秒。通過時の平均は0.01でも高かったが、同方式内では0.01に下げて平均が上がる結果は見られなかった。[比較の詳細](docs/experiments/small_2gate_success_route_16_v1.md#2026-12-22-蒸発率005の全10本と001の比較)

12月21日、通過時蓄積0.01の12地点・600試行が完了。Noneと完了時の既存結果と合わせて1,800試行を照合した。
全10本ずつの50Mの平均搬送数はなし217.94、通過時253.04、完了時232.72件／300秒。50M、1〜50Mの時間加重平均、地点別搬送数、50Mの接触率等でHolm補正後に有意差は出なかった。
最新のWord作業稿に合わせた各8本の論文用学習曲線、全10本の50M散布図、各6本の集計も含む再集計用CSVを追加した。[3方式の実験記録](docs/experiments/small_2gate_evap001_final_comparison_v1.md)

このファイルはコードと研究状況の同期用である。現状、結果、問題、次作業だけを簡潔に保つ。
記録の更新ルールは [RESEARCH_WORKFLOW.md](RESEARCH_WORKFLOW.md) にまとめる。
操作手順は [EXPERIMENT_WORKFLOW.md](EXPERIMENT_WORKFLOW.md) を参照する。記述が競合する場合はコードを優先する。
実験記録は `docs/experiments/` に比較実験ごとに1ファイル作り、同一条件のseed違いや追試をまとめる。
直近のScalar比較は [3方式比較](docs/experiments/pheromone_mode_front_dynamic_v1.md)、
Directionalは [分割方式比較](docs/experiments/directional_granularity_front_dynamic_v1.md) を参照。

## AROB提出まで残り9日の優先順位（2026-12-14）

AROB原稿の主題は、完了した搬送経路をフェロモンとして共有する方式の実装と評価に絞る。
蒸発率0.05で揃えた毎ステップ対成功時蓄積の直接比較を主結果とし、既存の各3学習seedから執筆を始める。
障害物なしのNone対成功時蓄積STの各10学習seedを補助比較に使う。
50Mで平均搬送数はNone 217.94件・ST 232.72件だったが、補正後の優位性や一貫した学習効率改善は確認していない。
各方式の最高・最低を1本ずつ除いた50Mの平均差はSTが13.20件多く、全10本の14.78件差に近かった。
上下を各2本除いた中央6本では50Mの平均差は+16.40件で、25～40MでもSTの平均搬送数が上回った。
モデルを選ぶ補助比較では、50Mの中央値に近い6本ずつを全12地点で固定する。50MはNone 203.90件、ST 253.93件。
同じ各6本の50Mの搬送1件あたり接触数は、None→STの順でロボット間1.34→1.04、棚4.43→3.42、壁0.28→0.30。[全12地点の接触集計](docs/experiments/small_2gate_learning_efficiency_v1.md#2026-12-18-中央値に近い各6本の接触数)。
方式全体の評価は[全10本を基準とする](docs/experiments/small_2gate_learning_efficiency_v1.md#2026-12-16-50mの中央値付近と両端を除いた集計)。
蒸発率0.05では、12月17日に追加seed 8～10も完了し、通過時蓄積・完了時蓄積とも各10学習seedの最終ONNXが揃った。
従来のseed 1～3の推論では平均搬送数は通過時278.9件、完了時218.3件。
12月18日に全20モデルを同じUnity版で再評価する `deposit_timing_eval_v1` を開始。300秒×5試行、計100試行で、最初の通過時蓄積seed 1の開始を確認した。
分泌時期・分泌頻度・報酬頻度を含む方式差として扱う。蒸発率0.01の直接比較は、両方式の評価が締切までに揃えば蒸発率への感度として追記する。
12月18日に通過時蓄積0.01のseed 1～10を50Mまで順に学習するバッチを起動し、seed 1の設定と学習開始を確認した。
推論は50M地点で、既存のフェロモンなし・完了時蓄積0.01と合わせて評価する。[3方式の実験計画](docs/experiments/small_2gate_evap001_final_comparison_v1.md)

1. 最優先の追加評価は、障害物なしの既存ST seed 4・8・5での推論中の読み取りオン・オフ。
   学習済み重みとConfigを固定し、オフ時だけフェロモン観測9成分をゼロにする。蓄積・蒸発・マップ出力を両条件で有効にする。
   共通の推論seed 1～3を各300秒。オンも同じ版で測り直す。計18試行、等速で約90分＋出力時間。
   12月16日に計18試行を完了。300秒あたりの平均完了数はオン239.1件、オフ234.2件だった。
   オンで増加したのは9組中4組で、搬送あたりのエージェント接触は両条件とも約1.16回だった。経路マップは両条件で保存済み。
   実行条件と出力は[読み取りオン・オフ比較](docs/experiments/small_2gate_pheromone_read_ablation_v1.md)。
2. 障害物ありは着手済み6本の最終ONNXが揃ったら、同一条件で300秒×3試行の予備比較まで行う。
   `gap_eval_v1` は12月14日23:27 JSTに全18試行を完了。平均搬送完了数はNone 202.0件、ST 200.3件。
   経路マップ864枚と集計CSVが揃った。詳細は[固定障害物環境の記録](docs/experiments/small_2gate_gap_closure_v1.md)。
3. 既存経路マップは同じタスクで蓄積域の差が逆に出る例を1図に絞る。
   需要変更、倉庫サイズ変更、軌跡ログの新規実装は提出後の候補とする。

執筆は既存結果で始め、追加データの締切目安は12月16日。オン・オフや障害物の結果が揃った分を追記する。
詳細は[学習効率比較](docs/experiments/small_2gate_learning_efficiency_v1.md)と[毎ステップ対成功時蓄積](docs/experiments/small_2gate_success_route_16_v1.md)。

## ここまでの方針（2026-12-11）

**10 seedの学習効率・搬送数の定量比較を執筆用の基準として残し、None/STの最終蓄積マップ比較と、有効性が現れる環境・問題設定の検討を進める。**
平均値はST寄りだが、多重比較補正後の有意差は確認できていない。ユーザーと指導教員の相談を受け、
既存条件へのseed追加だけでなく、成功経路の共有が役立つ条件を探索する。マップ比較の計画も維持する。
棚4・5の隙間だけを塞ぐ固定障害物環境を実装・検証した。新しいNone/ST Configを用意し、
台数16体・衝突時停止1秒は維持。台数削減・停止変更は未実施。

1. ST初期1/2/5Mの補完は完了。両方式10 seed×12地点×5試行＝1,200試行の集計・図を更新済み。
2. 既存の50M評価モデルの学習seed 1について、None/STを同じ推論seedで各300秒×1試行。
   50Mに最も近いcheckpointであり、学習終了時の最終保存モデルとは別。数値評価と同じモデルで揃える。
   両方式seed 1の推論・48マップずつの出力を確認し、対応する経路の比較図を作成済み。
   今回の搬送数はNone 304件・ST 38件。同じモデル・推論seedの旧評価274件・118件と異なる。
   旧評価との実行状態の差は未確定。今回の単一試行は旧10 seed集計に混ぜない。
3. seed 1だけでは典型的な挙動を見にくいため、方式ごとに成績が中央値に近い3モデルを比較する。
   同じ5推論試行が揃った学習曲線用10本の50M平均搬送数から、中央値への絶対差が小さい順に選ぶ。
   None seed 8・9・6、ST seed 4・8・5に固定した。既存の `ml route review None.unity` / `ml route review ST.unity` を改修済み。
   `route_mid3_v1` の全18試行が完了し、最終蓄積マップ864枚を確認した。
4. 48タスクそれぞれの蓄積が繰り返し現れたセルを一覧化した。入口1→棚5の北端への広がりはNoneで6/9、STで0/9。
   棚2→出口1では逆にSTで棚の奥側に広がる試行が多い。選定した6モデルの事例として扱う。
5. 新しい障害物環境では、まず同じ学習step予算の最終モデルでNone/STを予備比較する。
   途中checkpointの全地点推論は省略し、モデルとログは保存する。学習効率の改善はこの評価だけでは主張しない。
   2026-12-14に中断したST seed 2を再開し、ST seed 3も含め学習6本すべて完了。
   同日、最終モデル各3本の比較 `gap_eval_v1` も完了。
   `tr.py` の設定ファイル指定漏れで生成された障害物なしの `wh_small2Gate_none_v1_05`～`07` は削除済み。
   [固定障害物環境の記録](docs/experiments/small_2gate_gap_closure_v1.md)を参照。

収集設定は専用テストSceneで `Milestone Millions=50`、`Trials Per Model=3`、
`Fixed Duration=300秒`、`Base Trial Seed=1`、`Reseed Each Trial=on`、`Deterministic Inference=on`、
`Write Pheromone Reports=on`、`Record None Route Maps=on`、`Evaluation Id=route_mid3_v1`。
既存の `learning_curve_v1` の推論5試行・統計結果は保持する。
現行None_v4とST成功経路v3の成功時分泌・蒸発率0.01・セル2mを揃えて使う。
Noneの蓄積は記録専用で、エージェントへの観測・フェロモン報酬はゼロ。

このマップ比較は探索的な挙動確認とする。最終蓄積から通路の違いは読めるが、
混雑回避の成功やフェロモンが行動差を生んだ因果関係までは断定しない。
個別軌跡の追加記録は必須とせず、効率や停滞原因を詳しく測る場合の追加案に残す。
既存マップの一次確認例・収集計画・検証状況は[最終蓄積マップ比較](docs/experiments/small_2gate_route_map_visual_review_v1.md)、
操作は[実験手順](EXPERIMENT_WORKFLOW.md)を参照。

## 現在の結果・実装状況（2026-12-14）

- **バッチ推論の終了通知（2026-12-18）:** `run_inference.py` はUnityの終了コードと今回の完了マーカーを確認し、学習と同じWebhook設定で推論の完了または中断を通知する。[起動手順](EXPERIMENT_WORKFLOW.md#5-7-バッチ推論の終了をdiscordに通知する)を参照。

- **推論中のフェロモン読み取り切替（2026-12-14）:** `Mask Pheromone Observations` を有効にすると、
  観測9成分または27成分をゼロにする。蓄積・蒸発・経路図は各Configと出力設定に従う。
  `test_experiment.json` とcheckpoint完了マーカーに設定を記録。通常テストの読み取りオフは `read_off/` へ保存する。
  独立したUnityで切替13項目と既存出力の回帰チェックが通過。
  学習曲線ランナーでのオン・オフの分け方は[実験手順](EXPERIMENT_WORKFLOW.md)を参照。

- **障害物ありの学習中断後の確認（2026-12-14）:** 完了4本の最終ONNXは `Assets/Models` に揃い、元ファイルと一致。
  ST seed 2の最後の保存は12月12日06:13 JST、TensorBoardの最終記録は31,420,000 step。
  `--resume-batch --dry-run` はST seed 2の学習完了記録がないため停止する。詳細は[固定障害物環境の記録](docs/experiments/small_2gate_gap_closure_v1.md)。

- **中央3モデルずつの経路比較（2026-12-11確認）:** 300秒×18試行は全て正常終了。各方式432枚の経路マップは全て蓄積あり。
  今回の平均搬送数はNone 227.3件対ST 239.1件（+5.2%）。搬送1件あたりAgent接触は1.20対1.16、棚接触は4.31対3.81。
  [比較図](docs/images/route_mid3_v1_recurrence.png)はセルに蓄積が残った試行数を共通の0～9回で表示する。
  入口2→棚9ではNoneの方が棚の奥側へ広がり、棚2→出口1ではSTの方が奥側に広がった。
  STの平均蓄積セル数は全48タスクで増加24・減少24。混雑回避の因果は確認していない。
  数値と全タスクの図は[実験メモ](docs/experiments/small_2gate_route_map_visual_review_v1.md)を参照。

- **None/ST蓄積マップのseed 1比較（2026-12-11確認）:** 両方式とも300秒正常終了・完了マーカー・
  48PNG/49CSVを確認。STは短名フォルダ `step_049999967` に保存でき、旧出力失敗分は除外した。
  搬送完了はNone 304件対ST 38件、Agent接触/完了は1.059対1.500。
  非ゼロのマップは48/48対40/48。STの入口1→棚5に北端まで迂回する蓄積跡、
  Noneの棚6→出口1に複数通路への広がりがある。成功経路の重なりなので単体Agentの周回とは断定しない。
  [経路比較図](docs/images/route_review_v1_seed01_route_contrast.png)は各マップを個別正規化し、色の濃さで量を比較しない。
  旧評価の同一モデル・推論seed 1はNone 274件・ST 118件で、今回の値と一致しない。
  記録されたConfig/環境ハッシュ・推論設定とモデルの照合では不一致を認めなかったが、
  旧実行時のコード・Scene・開始時の物理/Decision周期の状態は未記録。差の原因は未確定。
  今回の1組で方式の優劣は結論せず、旧10 seed集計と分ける。詳細は[最終蓄積マップ比較](docs/experiments/small_2gate_route_map_visual_review_v1.md)。

- **ST画像保存の長いパスを修正（2026-12-10）:** PNGの保存先274文字でUnity Monoの
  `DirectoryNotFoundException` を再現した。画像出力オンの新規checkpoint結果は
  `checkpoint_tests/<評価ID>/step_<step数>/` へ短縮する（ST該当PNGは223文字）。
  旧名フォルダの完了マーカーがあれば既存結果を再利用し、図なし定量評価の配置は維持。
  未完了フォルダの退避名も短縮し、PNG書込失敗時の一時Textureの破棄を保証した。
  独立Unityで24項目・48PNG/145CSVの実書込と退避を検証、旧1,200試行も再検証済み。
  None seed 1は48PNG/49CSVと完了マーカーあり。STの失敗分CSVは保持し、画像0枚・マーカーなし。
  コンパイル完了後にST SceneをPlayし直す。None再実行は不要。実際のST再推論は本作業では開始していない。
  詳細は[最終蓄積マップ比較](docs/experiments/small_2gate_route_map_visual_review_v1.md)。

- **トレイル比較用Scene（2026-12-10）:** 1,105個のONNXから手選択しなくて済むよう、
  `Assets/Scenes/ml route review None.unity` / `ml route review ST.unity` を追加した。
  既存LearningCurveランナーで各Config・学習seed 1・50M近傍の評価checkpointを自動選択し、
  `route_review_v1` に300秒×1回・None記録オン・図出力オンで保存する設定。
  Prefabの設定上書き、対象ONNXと学習記録の存在、選択stepを静的に確認した。
  既存SceneとC#は変更せず、推論も開始していない。詳細は[最終蓄積マップ比較](docs/experiments/small_2gate_route_map_visual_review_v1.md)。

- **固定障害物環境（2026-12-06）:** Environment Preset / Generatorに固定直方体の配列を追加。
  25×40m・12棚の棚4/5間に中心XZ=(9.4,14)、幅XZ=(1.2,4.04)、高さ3mの壁を生成する
  `Small_2Gate_12Shelves_GapClosure_v1` を作成した。ほかの横断路・外周・ゲートは維持。
  `None_gapClosure_v1` / `STseparated_successRoute_gapClosure_v1` をカタログへ登録済み。
  学習・テストは既存SceneでConfigを選択して使い、見た目は `Warehouse > Preview > Gap Closure Warehouse` で確認できる。
  Unityで障害物130項目・既存起動26項目・プレビューのカメラと実配置を検証し、実際の描画も確認した。
  元None/ST Configと空障害物Presetの既存学習ハッシュは一致。学習・推論の新規実行とPlayer再ビルドは未実施。
  詳細と操作は[固定障害物環境](docs/experiments/small_2gate_gap_closure_v1.md)と[実験手順](EXPERIMENT_WORKFLOW.md)。

- **10 seedの全地点集計（2026-12-04）:** 両方式10 seedの全12地点・240モデル・1,200試行が完了。
  初期1/2/5Mを含め、設定一致・300秒正常終了を検証した。共通10～50Mの900試行は前回と同じ。
  初期の平均完了数は1MでNone 8.06対ST 9.30、2Mで12.78対10.12、5Mで31.30対28.62。
  序盤から一貫してSTが改善する結果ではない。
  50Mの平均完了数はNone 217.94対ST 232.72（ST約6.8%多い）、
  学習seed間SDは60.83対56.56。30Mで149.50対163.52、40Mで199.04対220.10。
  5 seed時よりSTの後半の平均完了数が高い傾向が強まったが、一貫した学習速度改善や確実な優位性は未確認。
  50MのAgent接触/完了のseed平均は1.246対1.012（ST約18.8%低い）。壁接触/完了は0.326対0.341。
  同じ学習seed番号の7/10組でSTの50M完了数が多く、追加seed 6・8の差が大きい。
  [10 seedの比較図](docs/images/small_2gate_learning_curve_v1_seeds_01_02_03_04_05_06_07_08_09_10.png)と
  [詳細記録](docs/experiments/small_2gate_learning_efficiency_v1.md)を更新した。検定結果は下記。
- **探索的有意差検定（2026-12-04）:** 各学習seedの5推論試行平均を1標本（各方式n=10）とした両側Welch検定。
  搬送数は10～50Mの9地点全てで未補正から有意差なし。50Mはp=0.5806、
  ST−Noneの95%CIは−40.42～+69.98件。50MのAgent接触/完了は未補正p=0.04155だが、
  搬送9地点＋接触3種類の計12項目のHolm補正後p=0.49864で有意差なし。
  同seed番号の対応検定による感度分析でも12項目補正後は全項目で有意差なし。
  同等性の証明とはしない。再計算スクリプトは `analyze_learning_curve_significance.py`、
  数値・方法・参照資料は[学習効率比較](docs/experiments/small_2gate_learning_efficiency_v1.md)に保存した。
- **追加推論の進捗（2026-12-04確認）:** `learning_curve_v1` の完了マーカーとCSVで確認。
  最終確認ではNone/STともseed 1～10の全12地点が完了。残りのモデル・試行はない。
  初回進捗確認時の残りはST seed 6～10の1/2/5M、15モデル・75試行だった。
  後続の途中集計では4モデルが追加完了し、その後15モデル全ての完了を確認した。
  設定は `Curve Config Id=STseparated_successRoute_v3`、`Trainer Seeds=6,7,8,9,10`、
  `Milestone Millions=1,2,5`、`Evaluation Id=learning_curve_v1`、図出力オフ等の従来条件を維持。
  初回進捗確認時は合計225モデル・1125試行。その後の10 seed集計は上記を参照。
  学習曲線runの蓄積マップPNGは出力されておらず、マップ比較用の収集は別作業として残る。
- **5 seedの学習効率比較完了:** `None_v4` と `STseparated_successRoute_v3` の16Agent条件を、
  同一PPO設定・trainer seed 1～5で50Mまで学習し、各runの途中ONNX 51個を保持した。
  共通の1・2・5・10・15・20・25・30・35・40・45・50Mの120モデル×5 trial seedを評価した。
  全600試行の設定一致と300秒正常終了を確認済み。
  5 seed平均完了数は25MでNone 117.88対ST 133.28、35Mで178.56対180.84、
  50Mで216.92対221.44。150件への初回観測到達はseed 1～5順に、
  Noneが30M・>50M・35M・30M・30M、STが45M・25M・25M・40M・25M。
  STは5/5 seedが到達したが、seed 1・4はNoneより遅く、一貫した学習効率改善は未確認。
  50MのAgent接触/完了のseed平均はNone 1.120対ST 0.934で、5組すべてSTが低い。
  報酬曲線の方式間比較は報酬設計差に注意が必要。
  通常STと成功経路STの最終モデル比較は蒸発率0.05同士で実施済みだが、
  今回の成功経路v3は蒸発率0.01で、通常STとの学習曲線比較は未実施。
  集計CSVは `results/learning_curve_analysis_v1_seeds_01_02_03_04_05/`。
  追加seedの内訳は、10～20MではST seed 4の低値とNone seed 4の高値が主に平均差を縮めた。
  seed 5は同じ地点ではSTが高い。35Mは追加2 seedともNoneが高いが、50Mは2 seedともSTが少し高い。
  元3 seedにもST seed 1とNone seed 2の低成績runがあり、元3 seed一様の改善ではない。
  [最終平均と各seedの比較図](docs/images/small_2gate_learning_curve_final_seed_panels_v1.png)を作成した。
  詳細・図・seed別到達表は[学習効率比較](docs/experiments/small_2gate_learning_efficiency_v1.md)。
- **初期地点の補完完了:** 再開後のNone seed 5の1/2/5Mも完了した。
  5 seed平均完了数は1MでNone 7.88対ST 12.20、2Mで3.56対8.48、5Mで30.24対34.32。
  初期地点を含めた図・最終比較表を更新済み。10～50Mの数値は前回と変わらない。
- **追加seed 6～8の学習完了（2026-11-29確認）:** None/ST成功経路の6 run全てで
  `training_status.json` の最終checkpointが50M以上であることを確認した。推論は12月2日の確認で9地点完了。
  2026-11-30、Unity用checkpointフォルダが未作成でモデル選択に失敗することを確認。
  `tr_learning_curve_seeds_06_08.txt` を指定して6 run×51個＝306 ONNXを
  `Assets/Models/<run ID>/` へコピーし、全ファイルが元のONNXと一致することを確認した。
  Unityのimport完了後にseed 6～8の推論を再Playできる状態。推論は本作業では開始していない。
- **seed 9・10の学習・取り込み完了（2026-11-30確認）:** 両Config×2 seedの4 runとも
  最終checkpointが50M以上、各51 ONNXがあることを確認した。
  未作成だったUnity用runフォルダへ `tr_learning_curve_seeds_09_10.txt` を使って計204 ONNXをコピーし、
  全ファイルの内容一致を確認。両Config・seed 1～10の全20フォルダに各51個、計1020個が揃っている。
  Unityのimport完了後に追加seedを推論できる状態。推論は本作業では開始していない。
  詳細は[学習効率比較](docs/experiments/small_2gate_learning_efficiency_v1.md)。
- **ST推論の停止調査（2026-11-26）:** 初回確認時はST seed 1・15Mモデルの1試行目まで記録されていたが、
  12:24には4試行目まで進行を確認した。最初の未完了CSVだけでは停止を断定できなかった。
  Editorログ約74 MBにRobotの逐次ログが大量にあり、
  調査時点でメモリ不足やC#例外は見つからなかった。原因は未確定。
  学習曲線テストSceneのDebug Log・Debug Raysをオフにし、
  `Write Pheromone Reports=off` なら終了時の図出力も省くよう変更した。
  12:27:17に15Mの全5試行が完了し、25Mの開始を確認した。5試行目は実時間約300秒で
  搬送完了1件だったため、Agentの行動停滞も疑われる。画面停止の原因と設定変更の効果は未確定。
  詳細は[学習効率比較](docs/experiments/small_2gate_learning_efficiency_v1.md)。
- **目視観察（未定量）:** STの推論では、空いている場所へ遠回りするように見えるAgentがいる。
  混雑を避けるための迂回か、目標への経路選択や迷走の結果かは分からない。
  フェロモンを判断に使った証拠ともまだ言えない。この挙動自体を研究上の観察対象とする。
  2026-11-27に以前の保存マップをAIが一次確認し、大きな迂回や環状の蓄積跡の候補を整理した。
  最新5 seedの学習曲線runのマップではない。詳細は[既存マップの定性レビュー](docs/experiments/small_2gate_route_map_visual_review_v1.md)。
- **旧runの扱い:** `wh_small2Gate_none_v1_01` ～ `_03` は最終checkpointが
  5000万step以上だが、2026-11-19時点で推論CSVに完了試行はない。
  上記の学習効率比較は別runの `None_v4` と `STseparated_successRoute_v3` を使用した。
  両Configのアセット値の差は名前・ID・`pheromoneMode` のみ。
  既存の毎ステップ方式 `STseparated_v6` は参考条件として残す。
- **次に確かめること:** 迂回が起きる条件と結果を測る。推論時に入口・棚・出口、
  配送/帰還ごとの移動距離・所要時間・接触、通路の利用を記録し、
  同じタスク条件でNoneとSTを比較する。現在のCSVには試行全体の完了数・接触・時間はあるが、
  個々の搬送経路は復元できない。経路が長くても待ち時間や接触を減らす場合と、
  単なる迷走で時間が延びる場合を分けて評価する。
- **その後の実験設計:** 二つの経路を選べる固定障害物で経路選択を調べ、
  続いてタスク需要の偏りを検討する。経路利用率・待ち時間・搬送所要時間を観察し、
  固定時間の完了搬送数も併記する。学習進行に応じたフェロモン影響の減衰は別の比較候補として残す。
  実施条件・優先順はNone比較と迂回の診断を見て決める。いずれも未実装・未検証。

## 直近の要点（2026-11-17確認時点）

- 狭い `Small_2Gate_12Shelves`・16Agentの成功経路方式で、蒸発率0.05
  `STseparated_successRoute_v2` と0.01 `STseparated_successRoute_v3` を
  各3 trainer seed×5 trial seedで比較。300秒の平均完了数は218.3対233.3、
  Agent接触は217.8対272.3、棚接触は1088.7対959.0。
  0.01の完了数はseed 1では減り、seed 3では大幅に増えた。
  最終マップ総量は約4.45倍になったが、判断時の観測と行動への利用は未確認。
  詳細は[成功経路方式の蒸発率比較](docs/experiments/small_2gate_success_route_evaporation_16_v1.md)。

- 狭い `Small_2Gate_12Shelves`・16Agentで毎ステップ分泌 `STseparated_v6` と
  成功経路分泌 `STseparated_successRoute_v2` を各3 trainer seed×5 trial seedで比較。
  300秒の平均完了数は278.9対218.3、Agent接触は263.9対217.8。
  成功経路方式は15組中2組でのみ完了が多く、完了1件あたりの棚接触は3.29対4.99。
  最終フェロモンマップの総量も試行平均28115対1146と大きく異なるが、判断時の観測は未計測。
  同一PresetのNoneは未比較。詳細は
  [狭い2ゲート倉庫の分泌方式比較](docs/experiments/small_2gate_success_route_16_v1.md)。

- 成功経路のみ分泌・報酬なしの `STseparated_successRoute_noRw_v1` は3 trainer seed x
  5 trial seedの推論を完了。平均完了372.1、Agent接触144.4。旧毎ステップ分泌・報酬なしは
  379.2、167.5。新方式の完了数はseed 1・2で多く、seed 3で大きく少ない。
  接触は全seedで少ないが、搬送数の一貫した改善はない。詳細は
  [成功経路のみ分泌](docs/experiments/success_route_deposition_16_v1.md)。

- 成功経路のみ分泌・報酬ありの `STseparated_successRoute_v1` は3 trainer seed x
  5 trial seedの推論を完了。平均完了381.7、Agent接触158.5。旧毎ステップ分泌
  `STseparated_v4` は385.5、155.9。新方式の1試行が安全タイムアウトで283.94秒に
  短縮されたため、同じ14組の300秒試行では完了384.9対386.0、接触157.3対154.9。
  改善は一貫せず、分泌時期・分泌回数・報酬頻度の効果は分離できない。詳細は
  [成功経路のみ分泌](docs/experiments/success_route_deposition_16_v1.md)。

- `STseparated_noRw_v1` の16Agent・trainer seed 1～3 × 推論seed 1～5を完了。
  300秒の平均完了数379.2、Agent接触167.5。報酬あり `STseparated_v4` は
  385.5、155.9。seed間の差は一貫せず、報酬の効果は未確定。学習時の
  `num_envs` は2対1で、成績への影響は未検証。
  詳細は [フェロモン報酬有無の比較](docs/experiments/pheromone_reward_ablation_16_v1.md)。

- 24Agent・None/STは各3 trainer seed x 5 trial seedの300秒推論を完了。
  平均完了は448.8/499.0、Agent接触は279.6/346.7。
  STの平均完了は50.2件多いが、seed 1・2ではSTが少なく、seed 3のNone低成績が
  平均差を大きく動かす。STの接触は全seedで多い。
  詳細は [24Agent有無比較](docs/experiments/agent_count_24_none_vs_st_v1.md)。
  16体との参考比較は [24Agent ST実験メモ](docs/experiments/agent_count_24_scalar_st_v1.md)。
- 16Agent・同一倉庫で、前方動的観測を使って再学習したv4は、旧観測v3に比べて
  300秒推論の完了数が平均307.5→385.5、Agent接触ペア数が587.3→155.9。
  trainer seed 3件 x trial seed 5件の全15組で、v4は完了が多く接触が少ない。
- これは**観測方式を変えた比較**であり、フェロモンによる改善を示す結果ではない。
  v3/v4とも `SubtaskSeparated + Scalar` で、フェロモン報酬も同じ。
- フェロモン方式None、ST、Taskを同条件で比較済み。各3学習seed x 5推論試行の平均完了数は
  371.7、385.5、383.7、Agent接触は164.9、155.9、153.3。Task/ST差は小さくseed別の優劣も不一致。
  観測とフェロモン報酬の効果は分離できていない。詳細は
  [3方式比較](docs/experiments/pheromone_mode_front_dynamic_v1.md)。
- `Directional + VectorField27` のST/Taskは各3学習seed x 5推論試行を完了。
  平均完了は326.9/343.9、Agent接触は156.1/152.9。seed別の優劣は一致せず、
  マップ分割方式の優劣は未確定。Scalar STとの比較では観測形式と報酬も異なる。詳細は
  [Directional実験メモ](docs/experiments/directional_granularity_front_dynamic_v1.md)。

## 研究の問いと検証方針（2026-10-26、未検証）

**主題候補:** 同じPPO・同じ倉庫条件で、Agent数を増やしたとき、フェロモンありは
フェロモンなし（None）より搬送効率の低下や混雑の悪化を抑えられるか。
比較対象はまず既存の `None` と `SubtaskSeparated + Scalar` とし、
マップの分割方式やDirectionalの優劣は別の問いとして扱う。
ここでの「スケーラブル」は本研究内のAgent数に対する性能変化を指し、
MAPPO/MAPFより優れるという主張ではない。

**現状と仮説の区別:** 現在の16Agent比較では300秒完了数の平均がNone 371.7、
ST 385.5だが、seed別の優劣は一貫せず、観測とフェロモン報酬の寄与も未分離である。
台数増加への優位性、混雑回避、フェロモン履歴の実利用はまだ示していない。
接触が多くても搬送への影響が小さい場合、接触数だけの差を主題の成果と見なさない。

**比較の進め方（予定）:**

1. 既存の1、2、4Agent診断で、単体でも起きる棚への突進・観測不足と、
   多Agent固有のゲート混雑・相互干渉を切り分ける。その後、同一レイアウト内で
   複数のAgent数（例: 4、8、16、さらに増やせる範囲）を設定し、
   各台数でNoneとSTを同じPPO設定・学習予算・報酬・観測の基礎部分・移動条件・
   倉庫Preset・trainer/test seed集合でそれぞれ学習・推論比較する。
   フェロモンの有無に伴う入力と報酬の差は記録し、報酬の寄与は別のアブレーションで調べる。
2. 主指標は**固定シミュレーション時間あたりの完全搬送数**とし、
   台数に対する完了数の曲線・増分を比較する。台数あたりの完了数、
   タスク所要時間、Agent接触/完了タスク、停止時間と発生位置（ゲート・通路）を補助指標にする。
   混雑回避を主張するなら、停滞が本当に減り、別の場所へ集中していないことを確認する。
3. フェロモンが判断に使える状態か、マップの更新・再訪間隔、再訪時の残存量、
   判断時に観測する近傍9セルの非ゼロ率・値を調べる。
   利用可能性の計測と、行動がそれに依存しているかの検証は区別する。
   `pheromoneRewardScale = 0` との比較で追加報酬と履歴観測の寄与も切り分ける。
4. 学習時とは異なる台数で同じONNXを評価する「台数変化への転移」は、
   各台数で学習し直した場合のスケーリングとは分けて記録する。
   16体を超える場合は現行2ゲート・18スポーン枠の不足や初期重なりを先に確認し、
   配置条件を変えるときはNone/STの両方で同じ条件にする。
   既存Configは上書きせず、版付きの新Configとrun IDを使う。

この比較で差が出なければ、「現行の倉庫・密度では履歴共有が必要な課題が弱い」
可能性として扱い、停滞が測定できる設定や履歴の鮮度が効く動的条件を
次の研究条件として検討する。差を作るためだけの環境変更とは区別する。

## 実装済み (Implemented)

### 環境・エージェント

- Unity + ML-Agentsの連続空間倉庫環境。Agentは `入口 -> 棚 -> 出口` を1Episodeとして搬送する。
- 出口はEpisode開始時に選び、棚到達後も変更しない。フェーズは `Delivering` と `Returning`。
- 行動は連続値の移動・旋回。基本観測8、12本のRaycast 48にフェロモン観測を加える。
  `LegacyScalar9` は合計65次元、`VectorField27` は合計83次元。基本情報には速度、角速度、
  フェーズ、棚と出口の相対位置が含まれる。
- `FrontDynamic19` をConfigで選択できる。前方180度の19方向をSphereCastで調べ、
  各方向に距離、棚/壁/Agent、他Agentの相対速度X/Zを入力する。合計観測数は
  `LegacyScalar9` で131、`VectorField27` で149。後退操作は残し、後方は観測しない。
- 帰還ゴールは選択されたゲートの全幅を線分として扱う。出口観測、距離短縮報酬、成功判定はすべて、
  Agent位置からその線分上の最近傍点までの距離・方向を使う。ゲートindexと観測次元は変更していない。
- ゲートのゴール幅とスポーン幅は分離しており、スポーンは従来どおりゲート端から0.5 m内側に配置する。

### フェロモン

- 2次元グリッドで、次のマップ分割を実装済み。

  ```text
  Shared:            全タスク共通1枚
  TaskSeparated:     入口 x 棚 x 出口
  SubtaskSeparated:  配送=入口 x 棚、帰還=棚 x 出口
  ```

- `TaskSeparated` は配送と帰還で同じ完全タスクマップを使う。`SubtaskSeparated` は両フェーズを別マップにする。
- セル内容は `Scalar` と `Directional` を選択できる。Directionalは分泌量で重み付けした実移動方向を
  蓄積・蒸発し、周囲9セルを `[正規化強度, Agentローカル方向X, Z]` の27値として観測する。
- Scalarだけが `log(訪問前セル値 + 1) * rewardScale` の報酬を返す。Directionalのフェロモン報酬は0。
- `Pheromone Deposit Timing` で従来の毎ステップ分泌と、完全搬送の出口到達後だけに
  配送・帰還の訪問セルへ各1回分泌する方式を選べる。後者では失敗経路を捨て、
  Scalarのフェロモン報酬は各フェーズ・各セルの初回訪問だけに与える。
  新Config `STseparated_successRoute_v1`（報酬あり）と
  `STseparated_successRoute_noRw_v1`（報酬0）を追加。11/09にPlayer再ビルド済み。
  `taskSeparated_successRoute_v1` もConfigカタログへ登録済み。
  成功経路・報酬あり/なしのseed 1～3は学習・推論済み。
  条件と比較上の注意は [成功経路のみ分泌](docs/experiments/success_route_deposition_16_v1.md)。
- `PhaseSeparated` は未使用かつ未実装だったため削除した。既存Asset互換のため `TaskSeparated=3` は維持した。

### 設定・記録

- `WarehouseExperimentConfig` がAgent数、報酬、移動、フェロモン条件を保持する。
- 新規Configの初期値は16Agent、Agent接触停止1秒、接触罰は各Agent -5。
  既存Configは停止0秒・接触罰-1を明示して旧ルールを維持し、複製時も旧値が引き継がれる。
- `WarehouseEnvironmentPreset` が倉庫形状、棚、ゲート、障害物、Unity側seedを保持する。
- Generatorの手動Inspector値から新しいEnvironment Presetを保存するEditorボタンを追加。
  既存アセットを上書きせず、保存後はGeneratorの手動Presetに設定する。Experiment Configは変更しない。
- Sceneに保存された倉庫はPlay時に無効化して作り直す。編集時の生成ボタンは、Config使用中なら
  Config/Environment Presetを適用したプレビューを作り、Generatorの手動Inspector値を復元する。
  Prefab本体では生成・削除ボタンを無効にする。棚一覧とゲート定義はGeneratorからManager/Pheromoneへ渡す。
- `Use Experiment Config = false` ではInspector値、trueではConfigのコピーを実効値として使う。
  ScriptableObject本体は実行中に変更しない。
- 起動時に全環境へ同じConfigを適用する。Configの `Agent Count` を1環境あたりの実行数として、
  不足分を指定された `Agent Prefab` から実行時複製し、超過した配置AgentをPlay中だけ無効化する。
  Cubeを動的に組み立てる方式は廃止し、配置個体とMesh・コンポーネント構成をそろえた。
- Managerの参照切れ、Agentの重複・別環境参照・登録漏れは停止し、自動調整後の実数も再検証する。
- `unity_experiment.json` にrun ID、trainer seed、Config/PresetのID・名前・GUID・内容ハッシュ、Scene、
  環境数、設定Agent数、実効Agent数を記録する。
- 2026-11-06、複数Playerによる同じJSONへの同時書き込みで起動停止する問題を確認し、
  共有違反時の短時間リトライをコードへ追加。Player再ビルド後の `--num-envs=2` 学習1runで
  両Playerが記録を保存して完了した。共有違反の再発はこのrunで確認されていない。
- 新しいJSONでは環境ごとに実効レイアウトの出典、寸法、生成棚数、ゲート数、棚Collider条件も記録する。
  自動テストは新しい記録の棚Collider条件と生成レイアウトを照合する。旧JSONは追加欄なしで読める。
- `Env ML.prefab` には1体を配置し、`taskSaparated_v2` の6体条件では同じ `Agent.prefab` を5体複製する。
- `Agent.prefab` のBehavior Parametersに旧 `16small01.onnx` は固定しない。学習時はTrainer、
  モデル比較時はTest RunnerがONNXを設定する。2026-10-23に `wh` で始まらない旧 `results/`
  44フォルダと、同名の旧モデル40件（ONNXとmeta）を削除した。新しい `wh` runは保持。

### 学習・テスト

- `tr.py` は `tr.txt` のrun列と `trainer_seeds` を使い、各runへ `mlagents-learn --seed` を渡す。
  seed数不一致、負数、重複は開始前に停止する。最終モデルをrun ID名へそろえて `Assets/Models` にコピーする。
- 新しい学習結果はConfig IDごとの `results/<Config ID>/<run ID>/` に保存する。
  `tr.py` の単一Config指定 `experiment_id` とバッチ指定 `experiment_ids` は同じ配置を使い、
  単一Configのrun IDは自由に付けられる。バッチのrun IDは従来のConfig ID付き形式を保つ。
  推論テストは新旧の結果配置から学習記録を探し、
  見つけた場所へCSV・フェロモン図を保存する。2026-11-19に既存65runを記録内のConfig IDで
  21フォルダへ移動し、全runのConfig ID・run ID一致と移動前後の総ファイル容量一致を確認した。
  旧配置を読む互換処理は、未移行の結果や旧設定向けに残す。
  Pythonの単一・複数Config dry-run、旧配置の `--resume-batch` dry-run、C#コンパイルは確認済み。
  Unity Editor/Playerでの新配置の実機確認は未実施。
- 学習中は次のイベント数を `StatsRecorder` でTensorBoardへ送る。

  ```text
  Warehouse/Task/ShelfReached
  Warehouse/Task/Completed
  Warehouse/Episode/Timeout
  Warehouse/Episode/Fall
  Warehouse/Collision/Wall
  Warehouse/Collision/Shelf
  Warehouse/Collision/Agent
  ```

- `WarehouseModelTestRunner` は複数ONNX x 複数試行、固定時間/固定達成数、安全タイムアウト、
  決定的推論、試行seed、終了時Play停止に対応する。
- `Skip Result Logging` をオンにすると、設定照合と推論は実行し、テスト時のCSV・JSON・フェロモン図は保存しない。
  既存の結果ファイルには触れず、試行の終了条件とPlay停止設定は維持する。
- テスト時は学習runのJSONからConfigを自動選択し、内容ハッシュと環境内Agent数を照合する。
  旧モデルや意図的な別条件には `ManualOverride` を使い、その事実をJSONへ記録する。
- 試行ごとにAgent、棚、タスク割当、フェロモン、計測値をリセットし、CSV、要約CSV、
  選択方式に応じた完全タスク/サブタスク別フェロモンCSV・PNGを出力する。Directionalでは方向X/ZのCSVも出力する。
- 壁・棚・Agent衝突を別々に計測する。配送中の目的棚への接触は棚衝突から除外し、目的外棚と
  帰還中の棚への接触を数える。同じ棚への継続接触と複数Colliderは1回にまとめる。
- Agent接触は継続中の同一ペアを1件として計測し、両者へ接触開始時に1回ずつ罰を与える。
  `Agent Contact Stop Seconds > 0` では両者を指定秒数停止し、停止中の押し合い罰は加えない。
  0では旧移動・押し合い罰を維持する。時間経過罰と距離短縮報酬は従来どおり。
- テストCSVと要約CSVは壁・棚・Agent別の衝突数を出力し、合計と1タスク当たり衝突には3種を含める。
- 新CSVの `agent_collisions` は接触したペアの物理イベント数。`collision_free_completed_tasks` は
  Agent接触なしで完了したタスク数。旧CSVのAgent衝突列は両者計上の可能性があり、直接比較しない。
- Config内容指紋はv5で分泌時期を含む。既存runのv2/v3/v4指紋は旧フィールドで検証し、
  旧学習モデルへ新しい分泌時期・停止あり条件・Ray方式を自動適用しない。
- Unityメニュー `Warehouse > Checks > Experiment Startup` に起動・リセット回帰チェック24件がある。
- 推論HUDは画面全体で代表1つだけを描画し、Agent数に応じた重複表示を防ぐ。画面高を超える場合は
  スクロールできる。完全タスク方式では3表示、サブタスク方式では実在する2表示を切り替え、
  選択レイヤーを床ヒートマップへ反映する。
- 選択レイヤーの棚IDと入口・出口ゲート番号をGame View上で示す。HUD標準幅は500pxで、
  各行の文字は折り返さず切り詰める。Unity実行での表示確認は未実施。

## 実験中 (Currently Testing)

- 複数Configを1つのPlayerへ同梱する `WarehouseExperimentConfigCatalog` と、Config IDを起動時に
  全学習環境へ適用する経路を実装。`tr_batch.txt` のID順・seed順で逐次学習する `tr.py` を追加した。
  run IDの衝突を開始前に検査し、Unityの記録と要求ID・seedを照合する。従来の `tr.txt` は維持。
  C#本体・Editorコードのコンパイル、Pythonの構文・ドライラン・記録照合を確認済み。
  11/09の初回バッチ起動はConfig ID末尾の余分な `_` でPlayerが終了。設定を訂正し、
  ローカルカタログとのID照合を学習前に追加した。バッチのrun IDはConfig IDの後に
  `number_separator`（既定 `_`）とseed番号を付け、Config ID自体は変えない。
  訂正後の9runドライランは成功。
  新方式で `STseparated_successRoute_v1` のseed 1は5000万stepの学習を完了。
  Python側がUnity記録のUTF-8 BOMを読めずコピーに失敗したため、BOM対応後にONNXを回収した。
  `--resume-batch` はConfig・seedと目標step到達を照合して既存runを再利用する。
  残る8runの学習と成功経路方式の推論は未実施。初回失敗runのログも `results/` に保持。

- `None_v1` のseed 1～3は5000万stepの学習と、固定条件によるONNX推論テストを完了した。
- 棚衝突の分離計測は実装済み。Unity実機で目的棚除外、継続接触の重複防止、新CSVを確認する段階。
- ゲート全幅のゴール領域化は実装済み。Unity実機で端付近からの帰還成功と表示を確認する段階。
- 推論HUDの単一表示、スクロール、完全タスク層選択は実装済み。多Agentかつ小さいGame Viewでの目視確認待ち。
- 次の推論ではAgent数を1、2、4体と段階的に増やし、単体方策の再現性と多Agent時の混雑を分けて確認する。
- Scalarの`SubtaskSeparated`は実効16Agentで学習・推論済み。旧run名の`six`は誤記。
  推論結果と条件は [16Agent実験記録](docs/experiments/subtask_separated_sixteen_agent_v1.md) を参照。
  前方観測をそろえたScalar TaskSeparated比較は完了。
- 接触停止1秒・Agent接触罰-5の `STseparated_v2` はtrainer seed 1、2で学習し、
  各モデル5試行の推論を完了。seed間差と安全性の追加検証中。詳細は
  [新ルール16Agent実験記録](docs/experiments/subtask_separated_sixteen_agent_contact_stop_v2.md) を参照。
- `STseparated_v3` / `Middle_2Gate_v2` の16Agent条件でtrainer seed 1～3を学習し、
  各最終ONNXを300秒 x 5試行で推論済み。旧run名 `v2` は設定指定ミスで別条件だったため、
  v3の反復結果には含めない。詳細は [v3実験記録](docs/experiments/subtask_separated_sixteen_agent_v3.md)。
- `STseparated_v4` / `Middle_2Gate_v2` の16Agent条件はtrainer seed 1～3で学習し、
  各最終ONNXをv3と同じ300秒 x 5試行で推論済み。詳細は
  [v3/v4観測比較](docs/experiments/front_dynamic_sensor_v4.md)。
- `None_v2` / `Middle_2Gate_v2` の16Agent条件はtrainer seed 1～3の学習と、
  各最終ONNXの300秒 x 5試行を完了。ST v4との比較は
  [3方式比較](docs/experiments/pheromone_mode_front_dynamic_v1.md)を参照。
- `taskSeparated_v3` / `Middle_2Gate_v2` の16Agent条件もtrainer seed 1～3の学習と、
  各最終ONNXの300秒 x 5試行を完了。9runのテストで学習Configとのハッシュ一致を確認。
- `STseparated_vector_v1_` / `taskSeparated_vector_v1_` はともにtrainer seed 1～3の
  学習と各5試行の推論を完了。学習/テストのConfig・環境Presetハッシュは一致。
  詳細は [Directional実験メモ](docs/experiments/directional_granularity_front_dynamic_v1.md)。
- 6Agent推論は `_01`～`_03` の300秒試行を完了。初回中断した `_03` も2026-10-12に再実行済み。

## 最新結果 (Latest Results)

### 16Agent・DirectionalのSubtaskSeparated / TaskSeparated比較

両方式とも3学習seed x 5推論試行、300秒・16Agentで完了し、Configハッシュ一致。
ST/Taskの平均完了数は326.9/343.9、Agent接触156.1/152.9、Agent非接触完了241.7/257.4。
Taskの完了数が平均17.1件多いが、seed 1ではSTが多く、方式の優劣は未確定。
最終マップの強度加重平均方向長はST 0.9478、Task 0.9184。これは相殺原因の直接証拠ではない。
Scalar ST v4の平均完了385.5との比較では、入力149対131次元とフェロモン報酬0対有りも
同時に変わるため、ベクトル情報の効果は断定できない。
詳細は [Directional実験メモ](docs/experiments/directional_granularity_front_dynamic_v1.md)。

### 16Agent・None / SubtaskSeparated / TaskSeparated比較

同じ前方観測・倉庫・接触ルールでNone v2、ST v4、Task v3を各trainer seed 1～3、
300秒 x trial seed 1～5で比較。15試行平均の完了数は順に371.7、385.5、383.7、
Agent接触は164.9、155.9、153.3、Agent非接触完了率は71.2%、74.3%、74.8%。
TaskとSTの差は小さく、seed別の優劣も一致しない。今回の入口2・棚12・出口2では
TaskもSTも48マップで、蓄積履歴の分け方が違う。情報共有とフェロモン報酬の寄与は未分離。
詳細は [3方式比較](docs/experiments/pheromone_mode_front_dynamic_v1.md)。

### 前方動的障害物観測・v3/v4比較

v3の `LegacyRay12` とv4の `FrontDynamic19` を、同じ環境Preset・報酬・16Agent・trainer seed 1～3、
各300秒 x trial seed 1～5で比較した。両条件とも学習/テストConfigのハッシュが一致。
15試行平均の完了数は307.5から385.5へ増加、Agent接触ペア数は587.3から155.9へ減少。
Agent非接触完了率は28.6%から74.3%。全15組でv4は完了が多くAgent接触が少ない。
前方観測の密度・検知方法・相対速度を同時変更したため、個別の寄与やフェロモンの効果は未判定。
詳細は [v3/v4観測比較](docs/experiments/front_dynamic_sensor_v4.md)。

### 16Agent・SubtaskSeparated・v3条件

`wh_middle2Gate_ST_16_v3_01`～`03` は同一Config/Presetのハッシュ、trainer seed 1～3で学習し、
テストでもハッシュ一致を確認した。1環境 x 16Agent、決定的推論、300秒 x trial seed 1～5。
平均完了数は順に291.8、314.6、316.2、平均Agent接触ペア数は557.4、579.6、625.0。
Agent非接触で完了した割合は平均値比で28.8%、30.3%、26.7%。搬送は成立しているがAgent接触は多い。
旧v1とは環境形状と報酬が複数変わっており、改善要因やフェロモンの効果は分離できない。
詳細は [v3実験記録](docs/experiments/subtask_separated_sixteen_agent_v3.md)。

### 接触停止ルール・16Agent・SubtaskSeparated

`wh_middle2Gate_ST_16_v1_01`、`_02` は同じ `STseparated_v2` / `Middle_2Gate_v1` のハッシュで、
各環境16Agent、trainer seed 1、2。決定的推論、1環境、300秒 x trial seed 1～5で評価した。
平均完了数は235.2対256.0、平均Agent接触数は540.6対479.8。`_02` は5試行すべてで完了数が多いが、
Agent非接触で完了した割合は30.53%対30.63%でほぼ同じ。壁・棚接触は `_02` が多く、
全接触の平均はほぼ同じ。学習seed2件だけでは安全性改善やフェロモン方式の効果を断定しない。
詳細は [新ルール16Agent実験記録](docs/experiments/subtask_separated_sixteen_agent_contact_stop_v2.md)。

### フェロモンなし `None_v1`

`wh_middle2Gate_single_none_v1_01`～`03` をPPO、5000万step、8環境 x 各1Agentで学習した。

| run | trainer seed | 最終累積報酬 | 終盤100万step平均報酬 | 最終Episode長 | 終盤100万step平均Episode長 | 終盤100万step完了数 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `01` | 1 | 214.379 | 218.743 | 659.2 | 718.4 | 1,398 |
| `02` | 2 | 220.893 | 218.571 | 701.5 | 745.4 | 1,347 |
| `03` | 3 | 232.348 | 220.089 | 838.1 | 727.7 | 1,376 |

- 3runとも終盤100万stepで平均報酬約219～220、平均Episode長約718～745に安定した。
- 最後のタイムアウトは `01` が3219万step、`02` が3668万step、`03` が876万step。終盤1000万stepは全runで0。
- 最初の完全達成は `01` が194万step、`02` が695万step、`03` が226万step。立ち上がりには差があるが終盤性能は近い。

### フェロモンなしONNX推論

各最終ONNXを、学習記録からConfigを自動選択し、内容ハッシュ一致を確認したうえで評価した。
条件は決定的推論、1環境 x 1Agent、trial seed 1～5、固定シミュレーション時間40秒 x 5試行。

| run | 平均達成数 | 達成数標準偏差 | 平均tasks/分 | 平均記録衝突数 | 衝突数標準偏差 | 平均衝突/タスク |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `01` | 2.2 | 0.4 | 3.3 | 1.2 | 0.980 | 0.533 |
| `02` | 2.0 | 0.0 | 3.0 | 2.0 | 1.789 | 1.000 |
| `03` | 2.2 | 0.4 | 3.3 | 1.4 | 1.960 | 0.700 |

- 全15試行で2件以上を達成し、合計32件。全試行が40秒の時間条件で正常終了した。
- 3モデルの達成性能はこの試行数では近く、学習ログ上の収束が最終ONNX推論でも再現された。
- Agent衝突は全試行0だが1体条件なので評価材料にならない。記録衝突は壁系のみで、合計は `01` が6、
  `02` が10、`03` が7。
- このテスト実行時の旧判定は `ShelfUnit` を衝突計測に含めないため、上表から棚衝突の有無や
  モデル間の衝突性能差は結論できない。
- `None` 条件のフェロモン出力は全ルートで0であり、設定どおりの結果。

### 棚衝突分離後のスモークテスト

2026-10-02に `wh_middle2Gate_single_none_v1_01` を決定的推論、1Agent、trial seed 1、40秒 x 1試行で確認した。

| 達成数 | 壁衝突 | 棚衝突 | Agent衝突 | 合計衝突 | tasks/分 | 衝突/タスク |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 2 | 0 | 6 | 0 | 6 | 3.0 | 3.0 |

- 新しい試行CSVと要約CSVに、壁・棚・Agent別の列が出力され、合計にも棚衝突が含まれることを確認した。
- 旧計測で見えなかった棚接触が1試行で6回記録された。原因やモデル間差を判断するには複数試行が必要。
- 同一モデルの再実行により `01` の旧5試行CSVは上書きされた。旧集計値は上表に記録済みだが、
  テストバッチ別保存が必要であることを再確認した。

### 旧フェロモンあり予備結果

`wh_middle2Gate_single_v1_01`～`03` をPPO、50,000,000ステップで学習し、各ONNXを
固定シミュレーション時間40秒 x 5試行で評価した。

| run | 最終累積報酬 | 最終Episode長 | 推論時の達成数 |
| --- | ---: | ---: | ---: |
| `01` | -19.704 | 49,999.0 | 0 |
| `02` | 214.487 | 717.7 | 10（各試行2） |
| `03` | -73.616 | 49,999.0 | 0 |

- `02`だけが全試行で達成した。`01`と`03`は最大Episode長付近へ張り付き、未収束とみられる。
- 旧runはtrainer seed未指定（`seed: -1`）。JSONには旧Config値16体が残る一方、当時の実装とPrefabから
  実効1体だった可能性が高いが確定できない。この結果は予備結果であり、方式比較の正式結果ではない。
- 過去のSmall環境結果とフェロモン画像は `results/` にあるが、統制された最新比較ではない。

### 6Agentフェロモンあり予備結果

- `wh_middle2Gate_six_v1_01`～`03` は、学習記録上の実効Agent数が各環境6体。
- 学習終了時は `_01` と `_03` がEpisode長49,999へ張り付き、`_02` はEpisode長約661、累積報酬約210で収束した。
- 2026-10-09に、1環境 x 6Agent、trial seed 1、決定的推論、シミュレーション300秒で評価した。

  | model | 達成 | tasks/分 | 壁 | 棚 | Agent | 合計 | 衝突/タスク |
  | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
  | `_01` | 0 | 0.0 | 4 | 3 | 10 | 17 | 算出不可 |
  | `_02` | 116 | 23.2 | 151 | 110 | 60 | 321 | 2.767 |
  | `_03` | 0 | 0.0 | 4 | 1 | 16 | 21 | 算出不可 |

- `_01`・`_03` の未達成と `_02` の高い達成数は学習ログの収束差と整合する。ただし各1試行のみで、
  衝突数はAgent数や達成数で正規化した追試が必要。
- `_03` の初回試行はScene Viewエラーで中断したが、2026-10-12の再実行は300秒で正常終了した。
  上表は再実行時に上書き保存されたCSVの値。

## 既知の問題 (Known Problems)

- `None_v1` のseed 1～3は1体・40秒 x 5試行でONNX推論の達成を確認したが、長時間・多Agent条件は未評価。
- Unityの環境生成、タスク抽選、観測ノイズ、スタック回避がグローバル乱数を共有する。
  trainer seedをそろえても、Unity側乱数の完全な条件一致は保証されない。
- `tr.py` は最終ONNXを採用する。固定validation seedでcheckpointを選ぶ仕組みはない。
  通常の `warehouse_training.yaml` は `keep_checkpoints: 5` のため過去の良好な方策を
  失う可能性がある。学習効率比較用YAMLでは100万step間隔・55件保持に設定したが、
  各checkpointの推論評価とモデル選択はまだ実装していない。
- フェロモン報酬scaleは0.0002、時間ペナルティは-0.001。セル値が約147を超えると、
  フェロモン報酬が時間ペナルティを上回る。6Agent推論の未達成run `_01`・`_03` は
  セル最大値が約1,899で狭い領域へ集中し、滞留を促す報酬ハックが疑われる。原因とは未確定。
  観察値と切り分け案は [6Agent・TaskSeparated実験](docs/experiments/task_separated_six_agent_v1.md) を参照。
- 学習ではフェロモンがEpisodeをまたいで蓄積するが、推論試行はゼロ初期化するため、開始時分布が異なる。
- 旧Configの `maxStepLimit` は50,000で、失敗Episodeが長くタイムアウト信号が疎になる可能性がある。
  `STseparated_v2` は15,000に短縮して学習済みだが、最適値は未検証。
- 旧CSVのAgent衝突は双方で数え得る。v3/v4の新CSVでは接触ペア開始数を計測しているが、
  個々の接触位置・停止時間とペナルティ付与の実機照合は未実施。
  達成0時の「衝突/タスク」が0になる表示も不適切。
- 棚衝突の分離計測とCSV出力は1モデル x 1試行で実機確認済み。目的棚除外と継続接触の判定は
  回帰チェック済みだが、モデル間比較には同一条件での再テストが必要。
- 同じモデルを再テストすると結果を上書きする。テストバッチ別保存と移動距離CSVは未実装。
- 成功時のみ分泌はコードと新Configを用意し、Player再ビルド済み。
  報酬ありseed 1の学習を完了し、推論は未実施。
  品質重み付け、拡散、衝突・混雑等の多チャネルは未実装。
- 成功時のみ分泌では初回完了までマップが空で、完了した遠回り・衝突経路も分泌される。
  報酬を各セル初回に制限しても、広い範囲を踏む方策への誘導は未検証。
- 完全タスク単位ではマップ数が `入口 x 棚 x 出口` で増え、フェロモン蓄積が希薄になる懸念がある。
- `Middle_2Gate_v1` の `presetId` は `environment_v1`、環境seedは0のまま。正式比較前に版付きIDへ直す。
- Generatorの棚Collider有無・Layer・TagはConfig/Presetには含まれず、Inspector値として残る。
  新しい学習JSONへの記録と自動テスト時の照合は実装したが、変更時は条件管理に注意が必要。
- 既存の16Agent結果に使った `Middle_2Gate_v1` はゲート幅10m、スポーン間隔1.5mで
  2ゲート合計14スロットしかなかった。空きスロットがないAgentは入口中心へ配置され、
  既存の中心スロットと重なり得る。接触ログの位置・時刻は未取得で寄与は未確認。
  新規 `Middle_2Gate_v2` はゲート幅15mで、同間隔なら2ゲート合計18スロット。
  v3で学習・推論済みだが、接触発生位置は未計測。
- `wh_middle2Gate_ST_16_v2_*` は意図したv3 Configではなく、旧 `STseparated_v2` /
  `Middle_2Gate_v1` で学習された。v3条件の比較結果に含めない。
- ローカルの `Middle_2Gate_v1` は学習後に `presetId` が `environment_v1` から変更されている。
  旧runの記録ハッシュとは一致しないため、旧ONNXの自動テストには元アセットの復元が必要。
- 現在Prefabが参照する `STseparated_v2` は `Middle_2Gate_v1` を指定する。
  旧Config内の20x55・1列x3棚はこの条件では使用されない。正式学習前に選択Configを確認する。
- 旧runは変更前Configの内容ハッシュを持つため、現在の1体Configとは一致しない。旧ONNXの確認には
  Manual Overrideが必要で、新しい正式runと混同しない。
- ゲート全幅化により出口観測、距離短縮報酬、成功判定の意味が変わった。既存ONNXは動作確認には使えるが、
  正式比較には新仕様での再学習が必要。
- 床ヒートマップは選択レイヤーごとの最大値で色を正規化するため、異なるレイヤー間で同じ色が同じ絶対値を
  表すとは限らない。共通スケール表示と複数レイヤー同時重畳は未実装。
- Directionalの最終方向値はCSVへ出るが、HUD/床表示は強度ヒートマップのみで方向矢印は未実装。
- `VectorField27` は観測数が83へ変わるため、65入力の既存ONNXとは互換性がなく再学習が必要。
- `FrontDynamic19` は観測数131/149へ変わるため新規学習が必要。前方のみを観測するので、
  後退中の障害物や他Agentは見えない。16Agentでの接触減少は確認したが、他条件での有効性は未検証。
- 2026-10-09の `_03` 初回推論中、Unity Editorが `RenderTexture.Create failed: width & height must be larger than 0` と
  `Graphics.SetRenderTarget called with bad depth RenderBuffer` を大量出力した。スタックは `UnityEditor.SceneView.DoOnGUI`
  のみで倉庫コードを含まず、Scene Viewのレイアウトサイズ0が原因とみられる。手動停止後は出力も停止。
  当該 `Editor.log` は約2.28 GBまで増大した。2026-10-12の再実行は正常終了したが、再発時はSceneタブのサイズまたはEditor Layoutを確認する。

## 次タスク (Next Tasks)

1. Unityメニューの24件版回帰チェックを実行する。STvectorの149次元学習・推論と
   方向CSV出力は確認済み。83次元の旧Ray組み合わせと、前方検知の直接目視は未確認。
2. 6Agentの`SubtaskSeparated`を正式に評価するなら、6体用の新Configとrun IDを作り、
   Playerを再ビルドして学習し直す。既存の16体Configと旧runを上書きしない。
3. Agent数を1、2、4体と段階的に増やして、棚衝突、Agent衝突、
   ゲート混雑、観測不足を切り分ける。Agent同士の衝突時に両者を終了・再生成する条件も比較候補とする。
4. None/ST/Taskの小さな平均差が再現するか、追加trainer seedや別密度・レイアウトで検証する。
   ST/Task差の評価前に、マップの使用間隔・再訪時の残存量・観測9セル値を測る。
   Noneとの比較ではフェロモン観測と追加報酬が同時に変わっている。
5. DirectionalのST/Task比較では、配送・帰還の分泌寄与と同一セルの逆方向寄与、
   再訪間隔を計測して相殺仮説を直接検証する。Scalarとの差は報酬と入力次元も異なるため区別する。
6. v4でも残るAgent接触について、スポーン直後の接触、接触位置・時刻、実停止時間を検証する。
   達成0時の「衝突/タスク」表示も直す。
7. 必要になった段階で、テストバッチ別保存、checkpoint選択、Unity乱数分離を実装する。
8. `pheromoneRewardScale = 0` と現行条件を比較し、情報共有と報酬の寄与を切り分ける。
9. 成功runのEpisode長を基準に、`maxStepLimit`短縮候補を決める。

直近の優先順位と迂回行動の評価方針は冒頭の「現在の方針」を参照。
学習進捗に応じた影響減衰の対象（報酬・観測・分泌など）とスケジュール、
障害物の条件、需要分布は未決定。

## 検討中 (Ideas Under Consideration)

- 2026-10-28の指導教員との議論: Scalarのフェロモン報酬を、現在位置の1セルだけでなく
  周囲3x3セルの値から計算する案。現行は分泌前の現在セル値から報酬を計算し、
  周囲9セルは観測に使っている。近傍値の集約方法と報酬ハックへの影響は未決定。
- 「良い」フェロモンからより大きい報酬を得る案。目的地までの距離の逆数などで
  重み付けする案が出たが、何を良い痕跡と定義するか、分泌時と受信時のどちらで
  品質を決めるかは未決定。まずSubtaskSeparatedで考える案だが、適用方式も未確定。
- 学習ステップ数または学習進捗に応じてフェロモン報酬を徐々に減らし、学習初期の
  安定化だけに役立てる案。減衰スケジュールと、報酬を固定した条件との比較方法は未決定。
  以上3案はいずれも未実装・未検証で、有効性は確認していない。
- 完全搬送成功時の分泌は実装済み。所要時間・経路長・衝突などによる品質重み付け、
  浸透・拡散は未実装の比較候補。
- 2026-11-19の案: 通過Agentの情報から、床セルへ残すスカラー値を決める小さなNNを学習する。
  学習時に多数Agentの状態や後の通過結果を使う教師を置き、実行時に得られる局所情報だけで
  書き込む値を予測する蒸留も候補。既存の読み手ONNXを固定する案と、読み手も再学習する案は
  分けて検証する。値の意味・教師信号・書き手への報酬・実行時の情報範囲は未決定。
  現行は固定量を分泌しており、この学習方式は未実装・未検証。
- 成功経路、衝突・混雑を別チャネルで保持する方式。移動方向チャネル自体は実装済み。
- 推論中に障害物を追加し、蓄積と蒸発による動的環境への適応を評価する。
- マップごとの未使用時間と再訪時の残存量を測り、未使用時だけ蒸発を止める条件を比較候補とする。
  凍結は未実装で、動的障害物がある場合の古い痕跡にも注意する。
- 衝突原因を、棚への衝突、Agent同士の回避失敗、ゲート付近の混雑、観測不足に分けて検証する。
- 混雑情報マップ案（未実装）: 現行の通過履歴フェロモンと比較するため、セルごとの現在のAgent密度、
  または直近の一定時間に通過したAgent数を共有する。現在の密度と短期の通過履歴は
  異なる情報として扱う。混雑を経路選択に活用するには近傍セルだけでは不足する可能性があり、
  進行方向の先や経路候補に関する情報の提示方法も含め、更新間隔・保持時間・観測範囲・
  自分自身の寄与の扱いは未決定。搬送完了数とAgent接触を同条件で比較し、
  混雑回避による別の場所への集中も確認する。AROB 2027の実施済み結果には含めない。
- 棚衝突へのペナルティ導入は、分離計測の結果を見てから決める。今回の計測実装では報酬を変更しない。
- Agent同士が衝突した場合に両者を同時終了・再生成する条件を設け、連続衝突や詰まりへの影響を比較する。
- 離散環境との比較、連続空間での道・車線の自己組織化。

## 設計判断 (Decisions)

- 出口はEpisode開始時に決め、棚へ向かう段階から最終出口を観測へ含める。
- 帰還ゴールは選択ゲートの中心点ではなく全幅の線分とし、観測、距離報酬、成功判定を同じ最近傍点定義へそろえる。
- マップ分割とセル内容を独立したConfig項目とし、組み合わせを起動時に制限しない。
- サブタスク方式は配送を `入口 x 棚`、帰還を `棚 x 出口` に分ける。完全タスク方式は従来互換で両フェーズ共有。
- 既存ONNX用の `LegacyRay12` を維持し、前方高密度の `FrontDynamic19` は新Configで明示的に選ぶ。
  フェロモン観測との組み合わせに応じて65/83または131/149次元とする。
- HUDは完全タスク方式では3表示、サブタスク方式では実在する `入口→棚` / `棚→出口` の2表示を使う。
- Unity固有条件はScriptableObject、PPO・trainer seed・`num_envs`はML-Agents側で管理する。
- 環境内Agent数は研究条件。並列環境数は実行情報として記録し、Config項目にはしない。
- Config使用時の `Agent Count` を実行値の正とし、Scene/Prefabの配置数は初期Agentの用意にだけ使う。
  手動設定モードでは従来の配置と `Auto Spawn Count` を維持する。
- 不足AgentはManagerの `Agent Prefab` からのみ複製する。Prefab未設定時は別形状の代替個体を作らず起動を停止する。
- 正式比較は版付きConfig/Presetを使い、既存Assetを上書きせずv2を作る。
- 学習Sceneの保存済み倉庫は実効条件の出典としない。Config変更後はSceneの再生成ではなく
  必要に応じて編集時プレビューを確認し、Playerを再ビルドする。旧Config値は互換性のため残す。
- ONNXテストは学習記録からConfigを自動選択する。異なる条件はManual Overrideとして明示する。
- checkpoint選択用validation seedと最終報告用test seedは分ける方針。
- 学習済みrun IDはTrainer記録との対応のため改名せず、誤った名前は実験メモで実効条件を明示する。
- 接触罰は連続接触につき両Agent各1回とし、停止の時間損失と通常の時間経過罰も残す。
  固定の移動報酬は追加せず、既存の距離短縮報酬と完了報酬を使う。新規Configは1秒・-5、旧Configは0秒・-1。

## 最近変更した主要ファイル (Files Changed Recently)

直近の主な更新: 前方19方向観測の下でScalarのNone/ST/Task、DirectionalのST/Taskを各3seed x 5試行で比較。コードの新規変更はない。

- `Assets/Scripts/WarehouseExperimentConfig.cs`
- `Assets/Scripts/WarehouseObservations.cs`
- `Assets/Scripts/WarehouseEnvironmentPreset.cs`
- `Assets/Scripts/Warehousegenerator.cs`
- `Assets/Scripts/WarehouseModelTestRunner.cs`
- `Assets/Scripts/WarehousePheromoneFinalReport.cs`
- `Assets/Scripts/WarehouseTrainingManager.cs`
- `Assets/Scripts/WarehouseRobotAgent.cs`
- `Assets/Scripts/WarehouseDebugHUD.cs`
- `Assets/Scripts/WarehousePheromone.cs`
- `Assets/Scripts/Shelfunit.cs`
- `Assets/Scripts/Editor/WarehouseStartupChecks.cs`
- `Assets/ExperimentConfigs/`
- `Assets/Prefab/Agent.prefab`、`Assets/Prefab/Env ML.prefab`、`Assets/Scenes/ml test.unity`
- `tr.py`、`tr.txt`、`EXPERIMENT_WORKFLOW.md`
- `docs/experiments/task_separated_six_agent_v1.md`
- `docs/experiments/subtask_separated_sixteen_agent_v1.md`
- `docs/experiments/subtask_separated_sixteen_agent_contact_stop_v2.md`
- `docs/experiments/subtask_separated_sixteen_agent_v3.md`
- `docs/experiments/front_dynamic_sensor_v4.md`
- `docs/experiments/pheromone_mode_front_dynamic_v1.md`
- `docs/experiments/directional_granularity_front_dynamic_v1.md`
- `RESEARCH_WORKFLOW.md`、`AGENTS.md`、`CLAUDE.md`、`GEMINI.md`

確認済み: 棚衝突版のUnity回帰チェック17件、6Agent・300秒推論の `_01`～`_03` CSV保存、
今回のC#本体・Editorコードの警告0・エラー0ビルド。新ルール `STseparated_v2` で2runの学習記録と
各5試行の推論CSVを確認済み。Configプレビューと起動時再生成の直接目視、更新版Unity回帰チェック、
停止秒数の実測は未実施。新Ray方式のUnity Editor回帰チェックは未実施だが、
v4の学習記録と推論CSV（3run x 5試行）は確認済み。

## 次回メモ (Notes for Next Session)

- 作業開始時にこのファイル、学習・テスト前に `EXPERIMENT_WORKFLOW.md` を読む。
- Unityで新しい編集時プレビューと保存済み倉庫の置換を確認する。Config選択中にInspector手動値が
  保たれること、Console/JSONの実効棚数と見た目の棚数が一致することを確かめる。
- `_03` 再テストは完了。次回は24件版回帰チェックと、追加Agentも円柱Prefabで生成されることを目視確認する。
- v4用Playerは2026-10-21に再ビルド済み。exe本体の日時は古いままだが、
  `App/ML-warehouse_Data/Managed/Assembly-CSharp.dll` とSceneデータは更新済みで、
  DLL内に `FrontDynamic19` / `WarehouseRayObservationFormat` の型名がある。
- v4の学習・推論は完了し、記録上は実効16Agent、`Middle_2Gate_v2`、
  学習/テストConfigのハッシュ一致を確認した。結果は[v3/v4観測比較](docs/experiments/front_dynamic_sensor_v4.md)。
- HUDはGame View右側に1枚だけ表示されること、`E×S×X` / `E→S` / `S→X` の選択と床表示が一致すること、
  Agent行が増えたとき縦スクロールできることを確認する。
- 旧中心点仕様の1体runは別条件として保持する。v3/v4はゲート全幅仕様・16体で学習し、
  観測方式のみを変えた比較として記録済み。
- 既存Configは `LegacyScalar9` のまま65次元。方向方式の新Configだけ `VectorField27` を選び83次元で新規学習する。
- `Shared` と `SubtaskSeparated` はコード実装済みだが、有効性を示す実験結果はまだない。
- 現在の未コミット差分にはUnityタイマー、IDE、QualitySettings、UserSettingsのローカル変更がある。
  研究ソースの変更として扱わない。
