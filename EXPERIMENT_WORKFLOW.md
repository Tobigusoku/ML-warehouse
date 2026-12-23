# 学習・推論テストの手順

このファイルは、このプロジェクトで日常確認、正式な学習、学習済みONNXの推論テストを
行うための手順書である。研究上の現在の実装状態は `RESEARCH_STATUS.md` を参照する。

## まず結論

作業は次の3種類に分ける。

| 用途 | 設定方法 | 結果の扱い |
| --- | --- | --- |
| 日常の動作確認 | Inspectorを直接編集 | 正式結果としては残さない |
| 正式な学習 | `WarehouseExperimentConfig` を選択 | run IDとプリセットIDを記録する |
| ONNX推論テスト | 学習記録からConfigを自動選択。必要時だけ手動上書き | 通常はCSVとフェロモン図を出力。動作確認では記録を省略できる |

正式な比較実験では、テストランナーが学習記録から**同じConfigアセットを自動選択**する。
学習用とテスト用に同じ値を手で二重入力しない。任意条件を試す時だけ、Inspectorで
`Manual Override`へ切り替える。

## 0. 最初に確認すること

1. Unityでプロジェクトを開く。
2. `Assets/Scenes/ml Training.unity` を学習用Sceneとして開く。
3. `Assets/Scenes/ml test.unity` をONNX推論テスト用Sceneとして開く。
4. Consoleにコンパイルエラーがないことを確認する。
5. Python/conda環境で `mlagents-learn` が実行できることを確認する。

```powershell
mlagents-learn --help
```

`python` がWindowsのStore用エイリアスを指していても、conda環境を有効化した後に
`mlagents-learn` が使えれば問題ない。

### 起動時のConfig・Agent数検証

- 学習Sceneに複数の `Env ML` を配置する場合、全Generatorで同じConfigアセットと
  `Use Experiment Config` の値を選ぶ。Inspectorのrun IDを使う場合も全環境でそろえる。
- 各 `Env ML` の下にGenerator、Manager、Agentを置き、PheromoneはManagerと同じObjectに付ける。
  Managerの `Warehouse Generator` と `Env Root` は同じ環境内を参照させる。
- Managerの `Agent Prefab` に `Assets/Prefab/Agent.prefab` を指定する。`Env ML.prefab` には設定済み。
- 配置済みAgentはManagerの `Robot Agents` に全て1回ずつ登録する。
  Config使用時は `Agent Count` が1環境あたりの実行Agent数になる。不足分はPlay開始時に自動生成し、
  配置数が多い場合は末尾のAgentをそのPlay中だけ無効化する。SceneやPrefab上の配置は変更しない。
- 参照切れ、重複登録、無効な登録Agent、別環境のAgent、Managerへの登録漏れは起動エラーになる。
  EditorではPlayが停止し、Playerでは終了コード1になる。
- `Agent Count` だけを変えてPlayerを再ビルドすれば、配置済みAgentを手作業で増減せずに学習数を変更できる。
  旧runのJSONには変更前Config（16体）の内容ハッシュが残るため、旧ONNXを評価すると自動選択で
  フィンガープリント不一致になる。旧モデルだけManual Overrideを使うか、不一致停止を一時的に解除する。
  新しい正式runでは不一致停止を有効に戻し、現在のConfigから学習とテストを行う。
  学習済みConfigを上書きしてエラーを回避しない。
- 配置済みAgentが不足している場合は、`Agent Prefab` をConfigのAgent数まで複製する。
  Mesh、Collider、Behavior、DecisionRequester、追加コンポーネントはPrefabを引き継ぐ。
  `LegacyRay12` ではフェロモン観測が `LegacyScalar9` なら65次元、`VectorField27` なら83次元。
  `FrontDynamic19` ではそれぞれ131次元、149次元になる。
  `Agent Prefab` が未指定のまま自動生成が必要な場合は起動を停止する。
  手動設定モードでは既存の `Auto Spawn Count` を使う。
- 初回開始と各推論試行の開始時には、全Agentを同時に入口付近へ配置する。
  AgentのCapsuleColliderと棚・壁のColliderを確認し、重なる候補は使わない。
  通常の18枠を優先し、足りない場合だけ入口プラットフォーム内の追加候補列を使う。
  安全な位置が人数分なければ重ねずに起動を停止する。入口数・ゲート幅・通常のタスク完了後の
  再スポーン処理は変更しない。18体超では通常の再スポーン時に従来の空き枠不足が起こり得るため、
  初回接触の解消と長時間運用中の接触解消は分けて評価する。
- 初回配置の抽選には独立した乱数を使う。学習開始時はEnvironment Presetのseed
  （0なら初期配置には固定の0）、推論試行では `Reseed Each Trial` のtrial seedを使う。
  同じ台数・レイアウト・trial seedなら、Noneとフェロモンありで初期位置が一致する。
  タスク抽選に使うUnity乱数系列は初期配置の抽選では進めない。
- 全環境の初期化・数の検証が完了してからConsoleとJSONへ実数を記録する。
  並列環境数は自動記録されるため入力不要で、学習8環境・テスト1環境でもよい。
  自動テストでは各倉庫内のAgent数を学習記録と照合する。旧JSONに実数がない場合は警告する。
- 今回のコードをビルド学習へ反映するにはPlayerを再ビルドする。古いAppには反映されない。

`unity_experiment.json` の追加項目:

```text
environmentInstanceCount: このUnityプロセスの有効環境数
totalAgentInstances: このUnityプロセスのAgent総数
environmentInstances[]:
  environmentPath: Scene名と階層パス
  configuredAgentCount: Configの期待数（手動モードでは0）
  effectiveAgentCount: 初期化後の実数
```

`num_envs` による複数Player全体の合計ではない。テストの `test_experiment.json` にも
`environmentInstanceCount` と `effectiveAgentCount` を保存する。

設定検証と試行リセットの回帰チェックはPlayしていない状態で、Unityメニューの
`Warehouse > Checks > Experiment Startup` から実行できる。Consoleに `PASS: 25 checks` が出れば成功。

帰還先は選択されたゲート中心の一点ではなく、ゲート全幅の線分である。出口観測、距離短縮報酬、
成功判定はすべてAgent位置から線分上の最近傍点を使う。出口indexと完全タスク識別は従来どおりである。

推論中の右側HUDは1枚だけ表示される。`TaskSeparated` の上部タブでは、`E×S×X` は完全タスクマップ1枚、
`E→S` は出口をまたいだ合算、`S→X` は入口をまたいだ合算である。`SubtaskSeparated` では実在する
`E→S` と `S→X` の2表示だけを使う。選択中レイヤーが床ヒートマップへ反映される。
選択中レイヤーの棚と入口・出口ゲートには、Game View上で棚ID、E番号、X番号の印を重ねる。
完全タスクで入口と出口が同じゲートの場合は印を1つにまとめる。HUDの標準幅は500pxで、
画面幅が足りないときは縮小する。1行の項目は折り返さず、幅からはみ出す部分を切り詰める。
表示が画面高を超えた場合はHUD内をスクロールする。

## 1. 実験プリセットを一度作る

正式な条件ごとに、環境用の `WarehouseEnvironmentPreset` と、実験条件用の
`WarehouseExperimentConfig` アセットを作る。

1. Projectウィンドウで `Assets` の下に `ExperimentConfigs/Experiments` フォルダを作る。
2. `Create > Warehouse > Environment Preset` を選び、現行の倉庫条件を
   `Small_2Gate_v1` のような名前で作る。
3. Environment Preset内の `Preset Id` を一意なIDへ設定する。ここには倉庫形状、棚、ゲート、
   障害物、柱、Unity側の環境seedを入れる。
4. `ExperimentConfigs` 側で `Create > Warehouse > Experiment Config` を選び、例として
   `TaskSeparated_v1` を作る。
5. Configの `Config Id` を一意なIDへ設定し、`Environment Preset` に手順2のAssetを割り当てる。

例:

```text
Asset name: TaskSeparated_v1
Config Id: task_v1
Environment Preset: Small_2Gate_v1
Pheromone Mode: TaskSeparated
Pheromone Content: Scalar
Pheromone Observation Format: LegacyScalar9
```

Experiment Configには、フェロモンのマップ分割・セル内容・観測形式・分泌量・蒸発率・セルサイズ・エージェント数・
移動パラメータ・報酬を入れる。環境形状はEnvironment Preset側だけで管理する。

注意:

- マップ分割は `None`、`Shared`、`TaskSeparated`、`SubtaskSeparated` を実装済み。
- セル内容は `Scalar` または `Directional`。Directionalは実移動方向を蓄積・蒸発し、フェロモン報酬を与えない。
- 既存ONNXを使うConfigは `LegacyScalar9` のままにする。`VectorField27` は観測数83になるため、
  そのConfigで新しく学習したONNXだけを使用する。
- 障害物観測の `Ray Observation Format` は旧runでは `LegacyRay12` のままにする。
  `FrontDynamic19` は前方180度を10度間隔の19本のSphereCastで調べ、各方向に
  距離、棚/壁/Agent判定、他Agentの相対速度X/Zを入力する。後退操作は可能なままだが、後方は観測しない。
  新方式では入力数が変わるため、既存Configを複製して新しいIDを付け、Playerを再ビルドして学習し直す。
- 値を変える時は既存Assetを上書きせず、`TaskSeparated_v2` のように新しいAssetを作る。
- `Pheromone Deposit Timing` は `EveryStep`（従来どおり毎行動で分泌）か
  `OnTaskCompleted`（棚を経て出口に到達した時だけ、配送・帰還の訪問セルへ各1回分泌）を選ぶ。
  後者では未完了の経路は分泌せず、Scalarのフェロモン報酬は各フェーズ・各セルの初回訪問だけに与える。
  分泌量は各訪問セルにつき `Pheromone Secretion Amount` 1回分となる。
  新方式は新しい版付きConfigで学習する。Configの公開フィールドが増えたため指紋はv5。
  旧v2/v3/v4の学習記録は従来方式として照合し、新方式を旧ONNXへ自動適用しない。
- `STseparated_successRoute_v1` は16Agent・フェロモン報酬あり、
  `STseparated_successRoute_noRw_v1` は同条件でフェロモン報酬0の新Config。
  現行の `STseparated_noRw_v1` と後者を比較すると分泌時期だけを切り分けやすい。
  学習前にTraining Scene/Prefabで新Configを指定し、Playerを再ビルドする。

## 2. 日常の動作確認をする場合

一時的に挙動を見たいだけなら、従来どおりInspector値を使う。

1. 対象Sceneで `Env ML` の中にある `WarehouseGenerator` を選ぶ。
2. `Use Experiment Config` をオフにする。
3. 倉庫形状をプリセットで確認するなら、Generator上部の `Environment Preset` にAssetを
   割り当てる。選択時に既存のGenerator値へ反映され、生成時・Play時にも再適用される。
   完全な手入力に戻す時は、この欄を空にする。
4. `WarehouseGenerator`、`WarehousePheromone`、`WarehouseTrainingManager`、
   `WarehouseRobotAgent` のInspector値を必要な範囲で変更する。
5. UnityのPlayを押す。

Consoleには `Source: Inspector` と表示される。これは動作確認用であり、正式比較の設定として
残す運用には向かない。

### 倉庫の編集時プレビュー

`WarehouseGenerator` の `倉庫を生成` は、Scene内の `Env ML` インスタンスで使う。
`Use Experiment Config` がオンなら、選択したConfigの `Environment Preset` を優先し、
未指定ならConfig内の旧環境値からプレビューする。生成後、Generatorの手動Inspector値は元に戻る。
オフなら従来どおりGeneratorの手動値または手動 `Environment Preset` を使う。

Prefab編集モードでは生成・削除ボタンは使えない。Prefab本体へ倉庫を保存しないためである。
既にSceneへ保存された倉庫があっても、Play開始時に無効化してConfigから再生成する。
**学習のためにSceneの倉庫を削除・再生成する必要はない。** プレビューは見た目確認用である。
テストSceneで `Auto From Training Record` を使う場合、Play時のConfigは学習記録から選ばれる。
編集時プレビューはGeneratorに現在指定されたConfigを使うため、テスト時と異なる可能性がある。

### 固定障害物を置く（2026-12-06追加）

`WarehouseEnvironmentPreset` の `Fixed Obstacles` に直方体の障害物を指定できる。
各要素の `Enabled`、`Center XZ`（X=横、Y=奥行きZ）、`Size XZ`（幅）、`Height`（高さ）を設定する。
高さは1m以上とし、位置と幅は倉庫のローカル座標で入力する。無効化した要素は生成しない。
壁として観測・接触判定されるため、報酬・観測数・行動の変更は不要。
任意の配置の到達性は自動保証しないので、変更後は棚やゲートが塞がっていないか確認する。

用意済みの環境は `Assets/ExperimentConfigs/Experiments/Small_2Gate_12Shelves_GapClosure_v1.asset`。
25×40m・12棚の棚4と棚5の間だけをオレンジ色の壁で閉鎖する。

- 見た目の確認: Playを止めて `Warehouse > Preview > Gap Closure Warehouse`。
  確認専用の別Sceneを開く。プレビューにはAgentや学習用Generatorを残さず、既存Sceneの設定は変更しない。
  未保存のSceneに内容がある場合はUnityの保存画面が出る。確認後はプレビューSceneを閉じる。
- 学習: 従来の `ml Training.unity` の各Env MLで `Use Experiment Config=on` とし、
  `None_gapClosure_v1` または `STseparated_successRoute_gapClosure_v1` を選ぶ。
  両Configは16Agent・衝突時停止1秒で、同じ障害物Presetを参照する。
- 推論: 新しい学習runのモデルを従来どおり評価する。学習記録から新Configが選ばれ、同じ障害物が再生成される。
- Player: 新Configはカタログに登録済み。今回のC#とAssetをPlayerに含めるには、学習開始前に再ビルドする。
- 手動配置: `Use Experiment Config=off`、`Environment Preset` を空、`Preset=Custom` にして
  Generatorの `Fixed Obstacles` を編集する。Preset指定中は生成時にPresetの値が再適用される。
- 検証: `Warehouse > Checks > Fixed Obstacles`。既存ハッシュ互換・壁検知・再生成・棚への静的到達性を確認する。

旧Presetの空配列/nullは従来の環境ハッシュを維持する。非空配列は無効な要素も含め、名前・有効状態・
座標・寸法・高さをハッシュへ含める。既存Assetの上書きはせず、新しい条件には新しいPreset/Configを作る。
新規学習を実行する際は、この文書の手順とAGENTS.mdのバックグラウンド実行・終了通知ルールに従う。

### Generatorの現在値から環境Presetを作る

1. Scene内の `WarehouseGenerator` で `Use Experiment Config` をオフにし、手動の
   `Environment Preset` を外す。`プリセット選択` は `Custom` にする。
2. GeneratorのInspector値を調整し、`倉庫を生成` で見た目を確認する。
3. `現在値を新規Environment Presetとして保存` を押し、
   `Assets/ExperimentConfigs/Experiments/` に新しい版名で保存する。
   `Preset Id` には保存したアセットのファイル名が入る。既存アセットや既存IDは上書きしない。
4. 保存したPresetはGeneratorの手動 `Environment Preset` に設定される。
   正式学習には、新しい `WarehouseExperimentConfig` アセットを作り、その
   `Environment Preset` に保存したアセットを指定する。既存の学習済みConfigは編集しない。

このボタンは倉庫の形状・棚・ゲート・障害物・柱・環境seedを保存する。
Agent数・報酬・フェロモン・Generatorの棚Collider設定は保存対象外。
Play中、Prefab編集モード、または `Use Experiment Config` がオンの間は保存できない。

## 3. 正式な学習をUnity Editorで行う場合

### 3-1. Unity側の準備

1. `ml Training.unity` を開く。
2. `Env ML` 内の `WarehouseGenerator` を選ぶ。
3. `Use Experiment Config` をオンにする。
4. `Experiment Config` に、今回使うConfigアセットを割り当てる。
5. `Experiment Run Id` に、今回の学習run IDを正確に入力する。

見た目を確認したい場合だけ、各SceneインスタンスのGeneratorで `倉庫を生成` を押す。
Consoleの実効レイアウト表示で、幅・奥行き・棚数・ゲート数を確認する。

例:

```text
Experiment Config: TaskSeparated_v1
Experiment Run Id: wh_task_v1_s01
```

Editorから学習する場合、`mlagents-learn --run-id` の値はUnity Editorへ自動では渡らない。
そのため、`Experiment Run Id` を同じ文字列で手入力する必要がある。

6. Play前に、Agent prefabの `Behavior Parameters` のBehavior Nameが
   `WarehouseRobot` であることを確認する。

### 3-2. Python/conda側で学習を開始

conda環境を有効化したPowerShellで、プロジェクト直下へ移動して実行する。

```powershell
mlagents-learn warehouse_training.yaml --run-id wh_task_v1_s01 --results-dir results/task_v1 --seed 1
```

`Waiting for Unity environment` と表示されたら、Unity EditorでPlayを押す。

開始直後のUnity Consoleで、次を確認する。

```text
Experiment Config
ID: task_v1
Source: Preset
Asset: TaskSeparated_v1
Pheromone Mode: TaskSeparated
```

この表示が期待と違う場合は、学習を進めず設定を見直す。

### 3-3. 学習後に確認するファイル

```text
results/task_v1/wh_task_v1_s01/
  configuration.yaml
  unity_experiment.json
  ...ML-Agentsが出力する学習結果...
```

- `configuration.yaml`: PPOなどPython/ML-Agents側の設定記録。
- `unity_experiment.json`: Unity側で使ったプリセットID・アセット名・Scene・保存日時の記録。

`unity_experiment.json` のrun IDが空、またはConfig IDが違う場合は、その学習結果を
正式な比較対象に入れない。

## 4. `tr.py` で連続学習する場合

`tr.py` は、ビルド済みの `App/ML-warehouse.exe` を起動して連続学習するための補助である。
Unity Editorを接続する手順とは別である。

### 4-1. 実行前の注意

- 実験Configを割り当てた状態で、Unityから `App/ML-warehouse.exe` をビルドしておく。
- ビルド前にTraining Sceneの保存済み倉庫を削除・再生成する必要はない。Playerは起動時に
  Configの実効レイアウトで倉庫を作り直す。見た目確認だけ編集時プレビューを使う。
- `tr.py` はビルド済みアプリを使うため、Editor上だけで変更したConfigを使う場合は再ビルドが
  必要。
- 正式なConfigではEnvironment Preset欄とプレビューに出る出典・寸法を確認する。
  Environment Presetが空なら旧Config内の環境値が使われ、Consoleにも警告が出る。
- `tr.py` はrun IDを `MLAGENTS_RUN_ID`、Config別のresults絶対パスを
  `WAREHOUSE_RESULTS_DIR` としてUnityアプリへ渡す。そのため、`unity_experiment.json` と
  ML-Agentsの出力は同じ `results/<Config ID>/<run-id>/` に保存される。
  `experiment_id` / `experiment_ids` を指定しない旧設定は従来の `results/<run-id>/` を使う。
  2026-11-19に保存済み65runはJSONのConfig IDに従ってConfig別フォルダへ移動済み。
  旧配置の読み取りは未移行データ向けに維持する。
- 修正前の古いビルドが `App/results/<run-id>/unity_experiment.json` へ保存した場合も、
  現在の `tr.py` は学習終了後に正規の結果フォルダへコピーする。
- 複数Playerを使う場合、古いビルドでは同じ `unity_experiment.json` への同時書き込みで
  `Sharing violation` が起こり得る。修正済みコードを使うにはPlayerを再ビルドする。
  再ビルド前は `extra_args=--num-envs=1` で実行する。
- `tr.txt` のprefixはUnityの実効Configに合わせる。`none` という名前だけでは
  フェロモンが無効にならず、起動時のConfigはビルド内のScene/Prefabで決まる。

### 4-2. `tr.txt` を設定する

例えば `wh_task_v1_s01`～`s03` をseed 1～3で実行するなら、未使用のprefixを選び、
`tr.txt` を次の考え方で設定する。

```text
runs=3
experiment_id=task_v1
prefix=wh_task_v1_s
digits=2
start=1
trainer_seeds=1,2,3

config=warehouse_training.yaml
env=App/ML-warehouse.exe
results=results
models=Assets/Models
behavior=WarehouseRobot

no_graphics=true
force=false
mlagents=mlagents-learn
extra_args=
```

これでrun ID `wh_task_v1_s01`、`s02`、`s03` にtrainer seed 1、2、3が順番に対応する。
`experiment_id` はConfigアセットの `Config Id` と完全一致させる。このIDでPlayer内のConfigを
選択し、保存先を `results/task_v1/<run-id>/` にする。run IDの命名はConfig IDから独立してよい。
単一Config指定でも、Configをカタログへ登録してPlayerを再ビルドしてから学習する。
旧設定ファイルで `experiment_id` がなければ、Player側で選ばれたConfigと平坦な結果配置を維持する。
`trainer_seeds` の個数が `runs` と違う、負数や重複がある場合は学習開始前に停止する。
各seedは `mlagents-learn --seed` へ渡され、ML-Agentsの `configuration.yaml` と
Unityの `unity_experiment.json` に記録される。`extra_args` へ `--seed` を重ねて指定しない。

`start=auto` では既存のrun番号の続きが使われるため、run ID末尾とseed番号が一致するとは
限らない。正式比較で `s01 = seed 1` のように揃える場合は、条件ごとに新しいprefixを使い、
`start` と `trainer_seeds` を対応させる。

### 4-3. 実行する

conda環境を有効化したPowerShellで実行する。

```powershell
python tr.py
```

### 4-3a. 1つのPlayerで複数Configを順番に学習する

`Assets/Resources/WarehouseExperimentConfigCatalog.asset` に登録したConfigは、その参照先の
Environment PresetとともにPlayerへ同梱される。Configを追加・変更した場合は一覧を更新して
**一度Playerを再ビルド**する。その後は登録済みConfigの切り替えだけなら再ビルドしない。
実行中のPlayerとPythonには、ソースや一覧の変更は反映されない。

新しいPlayerで `python tr.py tr_batch.txt --dry-run` を実行してrun IDを確認し、続けて
`python tr.py tr_batch.txt` を実行する。`experiment_ids` に並べたConfig IDを順に選択し、
各Configで `trainer_seeds` のseedを順番に学習する。`runs` は**各Configのseed数**とする。
run IDは `prefix + Config ID + number_separator + seed番号` で作られる。既定の
`number_separator=_` では `wh_middle2Gate_STseparated_successRoute_v1_01` となる。
`number_separator=-` にすれば `...v1-01`。Config ID末尾に `_` や `-` がある場合、
run ID側では末尾の区切りを一度取り除き、指定した区切りを1つだけ付ける。

`tr.py` はConfig IDを `WAREHOUSE_EXPERIMENT_CONFIG_ID` としてUnityへ渡し、同じPlayer内の全環境へ
同一Configを適用する。PlayerにIDがなければ起動時に停止する。学習中と終了後に
`unity_experiment.json` のrun ID、trainer seed、実際のConfig IDを照合し、不一致なら停止する。
各Configの結果は `results/<Config ID>/<run-id>/` に入る。ONNXのコピー先は従来どおり
`Assets/Models/<run-id>.onnx` で、モデル名にはConfig IDを強制しない。
`experiment_ids` はConfigアセット内の `Config Id` と完全一致させる。`prefix` に区切りの `_` が
あってもIDの末尾へ追加しない。`tr.py` は学習前と `--dry-run` 時にローカルのカタログを確認し、
登録外のIDには近い候補を表示する。ビルド済みPlayer内の登録内容はPlayer起動時にも検証する。
開始前に新しい階層と旧階層の全run IDの重複、および既存Modelsとの衝突を調べる。
バッチでは `force=true` を認めない。現在の `tr.txt` は `experiment_id=None_v4` を指定する。

学習自体が完了した後に `tr.py` のモデルコピーだけが失敗した場合は、
`python tr.py tr_batch.txt --resume-batch --dry-run` で再利用対象を確認し、
`python tr.py tr_batch.txt --resume-batch` で続きから実行する。
既存runは新しい階層と旧階層の両方から探し、UnityのConfig ID・seedとtrainerの最終stepが
目標step以上であることを確認してONNXを回収する。未完了runや不一致のrunは再利用せず停止する。
Unityの `unity_experiment.json` はUTF-8 BOM付きでも読み取る。

### 4-4. 学習中の段階別指標を確認する

学習効率比較では `tr_learning_curve.txt` を使う。`None_v4` と
`STseparated_successRoute_v3` を各trainer seed 1～3で順番に学習する。
専用の `warehouse_training_learning_curve.yaml` は通常のPPO設定を維持し、
`checkpoint_interval: 1000000`、`keep_checkpoints: 55` で
100万stepごとの途中モデルを残す。実行前に専用Player
`App/learning_curve/ML-warehouse.exe` とConfigカタログを確認する。

```powershell
python tr.py tr_learning_curve.txt --dry-run
python tr.py tr_learning_curve.txt
```

学習中のモデルは `results/<Config ID>/<run ID>/WarehouseRobot/` 内の
ML-Agents checkpointとして保存される。`tr.py` が `Assets/Models` 直下へコピーするのは
学習完了時の最終モデルだけ。途中ONNXをUnityで選ぶ場合は、学習完了後に次を実行する。

```powershell
python export_learning_curve_checkpoints.py --dry-run
python export_learning_curve_checkpoints.py
```

途中ONNXは `Assets/Models/<run ID>/<run ID>_step_<実際のstep数>.onnx` にコピーされる。
`.pt` と元のONNXは `results/` に残す。再実行時は同じファイルを再利用し、内容が異なる場合は
上書きせず停止する。途中モデルの固定seed推論は次の専用Sceneから実行する。

1. `Assets/Scenes/ml learning curve test.unity` を開き、`Env ML Learning Curve` の
   `WarehouseLearningCurveTestRunner` を選ぶ。
2. `Curve Config Id` を `None_v4` にしてPlayする。終了後、
   `STseparated_successRoute_v3` に変更して再度Playする。両Configは別バッチで実行する。
3. 各バッチはtrainer seed 1～3のrunから1・2・5・10・20・35・50百万stepに最も近い
   checkpointを自動選択する。1バッチ21モデル、計42モデル。
   `Trials Per Model=5`、`Fixed Duration=300秒`、trial seed 1～5を同じ条件にする。
   実時間の安全上限は1試行900秒に設定してある。各試行の `stop_reason` が
   `simulation_duration_target` か確認する。

出力は `results/<Config ID>/<run ID>/checkpoint_tests/<Evaluation ID>/<model name>/` の
`logTest.csv`、`logTest_summary.csv`、`test_experiment.json` に分ける。
学習効率の一括評価では `Write Pheromone Reports` をオフにして試行ごとの図出力を省く。
2026-11-26以降は、この設定がオフならPlay終了時のフェロモン図出力も省く。
専用Sceneの `WarehousePerformance` では `Enable Debug Log` と `Enable Debug Rays` を
オフにして実行する。EditorでSceneを開いたまま外部から変更した場合は、
次のPlay前にInspectorで両設定がオフであることを確認し、必要なら保存し直す。
図が必要な再評価ではこの項目をオンにし、別の `Evaluation ID` を使う。
実際のstep数はモデル名に入る。完了済みcheckpointは同じ設定なら次回Playでスキップする。
中断したcheckpointの部分結果は `_incomplete/` に退避してそのモデルを試行1からやり直す。
Play中のC#変更・再コンパイルは実行中の配列やタスク状態、Coroutineを保持できない。
`WarehouseTestScriptReloadGuard` がテスト中の再読み込みを検出するとPlayを停止する。
コンパイル終了後に再Playする。途中の試行をそのまま継続せず、未完了モデルを再評価する。
コード変更はPlayを停止してから行う。大量のNullReference等が出ているPlayは待っても復旧しない。
評価条件を変える場合は `Evaluation ID` も変え、既存の正式結果を上書きしない。
この自動選択はUnity Editor内で行う。評価完了後は次のコマンドで、
`learning_curve_v1` の42モデル×5試行、設定の一致、全試行の300秒正常終了を検証し、
trainer seedごとの5試行平均とConfigごとの3 seed平均を出す。

```powershell
python analyze_learning_curve.py
```

`results/learning_curve_analysis_v1/` に試行別、trainer seed別、Config別のCSVを保存する。
`threshold_summary.csv` には完了150・200・210件への初回到達checkpointをseed別に保存し、
50Mまで未到達なら到達stepを空欄にする。
Matplotlibが入ったPythonで実行すると `docs/images/small_2gate_learning_curve_v1.png` も更新する。
完了数はtrainer seedごとの線と平均を一緒に見て、15試行を独立した学習例として扱わない。
報酬はNoneとSTで設計が異なるため、報酬曲線の絶対値だけでは比較しない。

trainer seed 4・5を追加する際は、既存runに触れない専用設定を使用する。
学習用Player・Configカタログ・PPO YAMLは上記と同じで、Player再ビルドは不要。

```powershell
python tr.py tr_learning_curve_seeds_04_05.txt --dry-run
python tr.py tr_learning_curve_seeds_04_05.txt
python export_learning_curve_checkpoints.py --settings tr_learning_curve_seeds_04_05.txt --dry-run
python export_learning_curve_checkpoints.py --settings tr_learning_curve_seeds_04_05.txt
```

追加ONNXをUnityへimport後、`ml learning curve test.unity` のランナーで
`Trainer Seeds` を `1, 2, 3, 4, 5`、`Milestone Millions` を
`1, 2, 5, 10, 20, 25, 30, 35, 50` にする。`Curve Config Id` を
`None_v4` にしてPlayし、自動停止後に `STseparated_successRoute_v3` へ変更して再度Playする。
`Trials Per Model=5`、`Fixed Duration=300秒`、trial seed 1～5、
`Evaluation Id=learning_curve_v1`、`Skip Completed Checkpoints=on`、
`Write Pheromone Reports=off` など既存の評価設定は維持する。
各Configは45モデルを選ぶが、seed 1～3の既存7地点×3はスキップされ、
新規評価は各24モデル。20M～35Mの150件到達位置を25M・30Mで絞る。

既存の成功経路ST seed 1は35Mで111.2件、50Mで151.2件なので、
両Configの上記テストが終わった後、`Curve Config Id=STseparated_successRoute_v3`、
`Trainer Seeds=1`、`Milestone Millions=40,45` でもPlayする。
新seedで35M時点の完了数が150件未満、50M時点が150件以上のrunがあれば、
同じ設定でそのseedの40M・45Mも追加する。
追加地点の結果は既存と同じ `learning_curve_v1` に保存される。
集計スクリプトは追加地点が一部のrunにしかなくても、seed別の閾値表に取り込む。
両Configのテストが完了したら次を実行し、元の3 seed解析とは別のCSV・図を作る。

```powershell
python analyze_learning_curve.py --trainer-seeds 1,2,3,4,5
```

出力名には `_seeds_01_02_03_04_05` が付く。学習中にConfigアセットを変更しない。

2026-11-25に保存したテストSceneでは、実際の `Milestone Millions` は
`10, 15, 20, 25, 30, 35, 40, 45, 50`、`Trainer Seeds` は `1, 2, 3, 4, 5`。
2026-11-27に両Config・全5 seedの10～50Mの9地点の完了を確認し、
既存の初期地点を含む540試行を検証・集計した。
seed 1～3の1・2・5Mは既に評価済みだが、seed 4・5の1・2・5Mは含まれない。
`analyze_learning_curve.py --trainer-seeds 1,2,3,4,5` は共通の10～50Mを使い、
一部seedだけにあるcheckpointはseed別CSVへ残す。
新seedの初期段階も5 seedで比較する場合は、両Configについて
`Trainer Seeds=4,5`、`Milestone Millions=1,2,5` を同じ評価設定で追加実行する。
計12モデル・60試行で、実時間倍率1なら合計約5時間。既存seed 1～3は再実行不要。
追加完了後は上記の5 seed用解析コマンドを再実行すると、初期地点も5 seed平均・図に含まれる。
2026-11-27に初期地点の補完も全て完了し、上記コマンドで全120モデル・600試行を検証した。
現在の5 seed図・CSVは1・2・5Mを含む12地点を表示する。以前の540試行集計は補完前の確認記録である。

新しい学習では、次のイベント数がML-Agentsのsummary区間ごとの合計としてTensorBoardへ出る。

```text
Warehouse/Task/ShelfReached
Warehouse/Task/Completed
Warehouse/Episode/Timeout
Warehouse/Episode/Fall
```

棚到達だけ増えて完全達成が増えない場合は棚から出口の区間、両方増えずTimeoutだけ増える場合は
棚へ向かう区間を優先して調べられる。これはイベント数であり、成功率そのものではない。

学習終了後、選ばれた最終モデルは次の名前にそろえられる。

```text
results/task_v1/wh_task_v1_s01/wh_task_v1_s01.onnx
Assets/Models/wh_task_v1_s01.onnx
```

拡張子はML-Agentsの出力により `.onnx` または `.nn` になる。

## 5. ONNX推論テストを行う

### 5-1. 自動方式の前提

自動方式では、モデル名を学習run IDとして扱う。たとえば
`wh_task_v1_s01.onnx` をテストする時、ランナーは次を読む。

```text
results/task_v1/wh_task_v1_s01/unity_experiment.json
```

そのJSONの `presetAssetGuid` を使って、学習時のConfigアセットを自動で選択する。
既存の `results/<run-id>/unity_experiment.json` も探す。同じrun IDの記録が複数見つかったら
誤選択を避けるため停止する。Config別フォルダ名とJSON内のConfig IDも照合する。
テストCSVとフェロモン図は見つけた学習結果フォルダへ保存する。
ビルド版で学習してGUIDが記録されていない場合、Editorテストではプロジェクト内のConfigを
検索し、Config ID、アセット名、内容ハッシュから自動選択する。その後、学習時に記録された
ConfigとEnvironment Presetの内容ハッシュを照合する。

- Config GUID/ID/内容ハッシュと、Environment Preset GUID/ID/内容ハッシュが一致すれば
  テストを続ける。
- Configが異なる、または学習後に同じAssetを編集してハッシュが異なる場合は、標準設定では
  テストを停止する。
- 学習結果フォルダまたは `unity_experiment.json` がない古いモデルは、自動方式ではテスト
  できない。その場合は手動上書きを使う。
- 指紋バージョンを持たない古いJSONは、アセットIDだけを照合して警告を出す。
  学習時の設定値まで完全に検証したい比較実験では、新しい形式で学習し直す。
- v2指紋の学習記録は旧フィールドで照合する。接触停止を有効にしたConfigは旧モデルへ
  自動適用しない。v3指紋は接触停止秒数、v4指紋はRay観測方式、v5指紋は分泌時期も含む。
  v2/v3の旧学習モデルに `FrontDynamic19` を自動適用しない。
- 同じConfig IDのアセットが複数あり、内容ハッシュでも一意に決められない場合は、誤った
  Configを適用せずテストを停止する。正式Configには一意なConfig IDを付ける。
- 1回のテストバッチには、同じConfigで学習したモデルだけを入れる。異なるConfigのモデルが
  混ざると、最初の不一致モデルでバッチを停止する。

### 5-2. テストランナーを設定する

1. `ml test.unity` を開く。
2. `Env ML` に付いている `WarehouseModelTestRunner` を選ぶ。
3. **Playを押す前に**、次を設定する。

- `Models`: テストするONNXを順番に追加する。モデル名は学習run IDと一致している必要がある。
  `Find inference models` でConfig IDやrun名を入力して候補を絞り込み、必要なモデルにチェックを入れて
  `Set Models` を押すと、チェックしたモデルで `Models` を置き換える。
  続けて推論を始める場合は `Set Models and Play` を使う。
  `Models assigned for Play` が実際の登録数で、候補のチェック数とは別に表示される。
  初期表示は `Assets/Models/` 直下の最終モデル。候補に学習途中のモデルも表示するには
  `Final models only` を解除する。途中checkpointの評価は学習曲線用ランナーを使う。
- `Config Source`: 通常は `Auto From Training Record`。
- `Test Batch Id`: テスト全体を表すID。例: `test_task_v1_s01`。
- `Fail On Config Fingerprint Mismatch`: 正式比較ではオン。
- `Trials Per Model`: 各モデルを同じ条件で繰り返す回数。
- `Stop Condition`: 1試行の終了条件。
  `Fixed Completed Tasks` は全エージェントの合計タスク達成数、`Fixed Duration` は
  シミュレーション内の経過秒数で終了する。
- `Completed Tasks Per Trial`: `Fixed Completed Tasks` での1試行の目標達成数。
- `Duration Seconds Per Trial`: `Fixed Duration` での1試行のシミュレーション時間。
- `Safety Timeout Seconds Per Trial`: 停滞時に試行を打ち切る実時間の上限。0で無効。
- `Reseed Each Trial`: オンにすると各試行前にUnity乱数を再設定する。正式比較ではオンを推奨。
- `Base Trial Seed`: 試行1のUnity seed。試行Nには `Base Trial Seed + N - 1` を使うため、
  モデル間で同じ試行seed集合を共有できる。
- `Is Test Mode`: オン。
- `Run On Play`: オンにすると、Play開始時に自動でテストする。
- `Skip Result Logging`: 動きだけ見たい場合にオン。CSV、テストJSON、フェロモン図、テスト環境のJSONを保存しない。
  学習済みモデルのConfig照合には既存の `unity_experiment.json` を読み込む。
  既存の結果ファイルは上書き・削除しない。Unity Consoleの進捗表示は残る。
  正式な記録を残すテストではオフに戻す。
- `Record None Route Maps`: 初期値はオン。Noneを観測・フェロモン報酬ゼロのまま、
  比較用の配送 `入口×棚`・帰還 `棚×出口` のマップを記録する。
  分泌タイミング・分泌量・蒸発率・セルサイズは選択中のConfigの値を使う。
  現行 `None_v4` は成功時分泌・蒸発率0.01で、`STseparated_successRoute_v3` と揃う。
  通常テストでは図出力に合わせて有効になる。学習曲線テストでは
  `Write Pheromone Reports=on` も必要。`Skip Result Logging=on` なら蓄積しない。
- `Deterministic Inference`: 比較実験ではオンを推奨。
- `Mask Pheromone Observations`: オンにすると推論中のフェロモン観測を同じ次元数のゼロで置き換える。
  通常の読み取りはチェックを外す。蓄積・蒸発と、出力設定に従った経路図の保存は継続する。
  設定はバッチ開始時に固定され、`test_experiment.json` の `pheromoneObservationsMasked` に残る。
  通常テストの読み取りオフ結果はrunフォルダ内の `read_off/` に保存される。
- `Stop Play Mode When Finished`: オンにすると全モデル完了時にPlay Modeを自動停止する。

自動方式では、`WarehouseGenerator` の `Experiment Config` をテストのために手で設定しない。
テストランナーがGeneratorの初期化前に設定する。
`Skip Result Logging` をオンにしても終了条件と `Stop Play Mode When Finished` は変わらない。

テストランナーを使う場合、Behavior Parametersへ各ONNXを手で設定する必要はない。
ランナーがModels配列のモデルを各Agentへ順に設定する。
`Agent.prefab` に既定のONNXは埋め込んでいない。ランナーを使わず単独で推論する場合は、
観測数とConfigが一致するモデルをBehavior Parametersへ手動で設定する。

### 5-3. 任意Configで手動上書きする場合

学習時とは違う条件で挙動を見たい時だけ、`WarehouseModelTestRunner` の設定を次のようにする。

```text
Config Source: Manual Override
Manual Experiment Config: 任意のWarehouseExperimentConfig
```

この場合も、テスト結果の `test_experiment.json` に `ManualOverride` と、学習時Configとの
一致/不一致が保存される。正式な再現テストと混同しない。

### 5-4. テストを実行・確認する

1. Playを押す。
2. Consoleで `Config source: AutoFromTrainingRecord` と選択されたConfig名を確認する。
3. 続いて `Experiment Config` の表示で、`Source: Preset`、Config ID、Asset名が期待どおり
   であることを確認する。
4. 全モデルのテスト終了後、Play Modeが自動停止することを確認する。

モデルごとの出力先:

```text
results/<Config ID>/<model-name>/
  logTest.csv
  logTest_summary.csv
  test_experiment.json
  pheromone_trials/
    trial_01/
      pheromone_final.csv
      pheromone_final.txt
      pheromone_routes/
        summary.csv
        route_e1_s1_x1.png
        route_e1_s1_x1.csv
        ...タスクごとのPNGとCSV...
    trial_02/
      ...
```

- `logTest.csv` には1試行を1行として、試行番号、試行seed、達成タスク数、壁・棚・Agent別の衝突数、
  3種の合計、シミュレーション時間、実時間、単位時間あたりの達成数、1タスクあたりの衝突数、
  停止理由、Agent接触なしで完了したタスク数を保存する。棚衝突は、配送中の目的棚への接触を除外し、
  目的外棚と帰還中の棚を数える。新CSVの `agent_collisions` は同一ペアの継続接触を1件とする。
  旧CSVでは両Agent側で数えた可能性があり、新CSVと件数を直接比較しない。
- `logTest_summary.csv` には、その時点までに完了した試行について、壁・棚・Agent別衝突を含む
  主要指標の平均と母標準偏差を保存する。
- CSVは各試行の終了ごとに更新するため、途中停止しても完了済み試行は残る。
- 各試行の開始時に、成功時に棚へ追加された荷物、棚の重量・ハイライト、タスク割当、
  フェロモン、Agentの位置・物理状態・達成数・衝突数・移動距離をリセットする。
  倉庫生成時から棚に置かれていた荷物は残す。再配置後から計測するため、テレポートは移動距離に含めない。
- `test_experiment.json` には、テストが自動選択か手動上書きか、学習時のConfig、
  実際に適用したConfig、設定内容の一致判定に加えて、終了条件、試行回数、試行seed設定を保存する。
- 各 `pheromone_trials/trial_XX/pheromone_routes` には、その試行終了時点のマップが入る。
  `TaskSeparated` は完全タスク別、`SubtaskSeparated` は配送 `入口 x 棚` と帰還 `棚 x 出口` 別になる。
  Directionalでは強度PNG/CSVに加え、倉庫ローカル方向X/ZのCSVを出力する。
  記録専用NoneもSubtaskSeparatedと同じ命名で出力する。2ゲート・12棚なら48枚。
  記録専用かどうか、記録マップの方式・分泌タイミング・分泌量・蒸発率・セルサイズは
  `test_experiment.json` の `recordNoneRouteMaps` / `recordedMap...` に保存する。
- 同じモデル名を再テストすると、同じ場所の `logTest.csv` とフェロモン出力を上書きする。
  現状では、再テスト前に結果を別名で退避するか、モデル/run IDを新しくする必要がある。

`results/<Config ID>/<Test Batch Id>/unity_experiment.json` はテスト環境の起動時に一度だけ書かれる。

記録用マップの追加だけなら学習し直す必要はない。新しい推論でマップを収集する。
既存の学習曲線結果を保持して最終モデルだけ再評価する場合は、専用Sceneで
`Milestone Millions=50`、目的の `Trainer Seeds`、`Write Pheromone Reports=on`、
`Record None Route Maps=on`、**別の `Evaluation Id`（例: `route_review_v1`）** を使う。
NoneとSTの記録マップを比較する際は、分泌タイミングと蒸発条件も揃える。
通常テストで既存runを再推論する場合は、上記のとおり既存結果の退避が必要。
未移行の旧runのモデル別テスト結果は従来の `results/<model-name>/` に保存される。

### 5-5. 中央付近の3モデルずつで最終蓄積マップを比較

既存の5試行平均搬送数で、各方式の中央値に近い50M評価モデルを3本ずつ選んだ。
専用Sceneを1つずつ開いてPlayする。

- `Assets/Scenes/ml route review None.unity` で `None_v4` の学習seed 8・9・6を実行する。
- `Assets/Scenes/ml route review ST.unity` で `STseparated_successRoute_v3` の学習seed 4・8・5を実行する。

`WarehouseLearningCurveTestRunner` がConfig・学習seedから50Mに最も近いcheckpointを選び、
学習時のConfigで実行する。各モデルを共通の推論seed 1・2・3で300秒ずつ評価し、
方式ごとの3モデルが完了するとPlayを自動停止する。Unity EditorからPlayするだけで実行できる。

既存の学習曲線テストSceneを使う場合は、以下の設定を適用する。
進行中の推論を終えてPlayを停止してから、`ml learning curve test.unity` の
`WarehouseLearningCurveTestRunner` を次の設定にする。

```text
Milestone Millions: 50
Trainer Seeds: Noneは8,9,6 / STは4,8,5
Trials Per Model: 3
Stop Condition: Fixed Duration
Duration Seconds Per Trial: 300
Safety Timeout Seconds Per Trial: 900
Reseed Each Trial: on
Base Trial Seed: 1
Deterministic Inference: on
Evaluation Id: route_mid3_v1
Skip Completed Checkpoints: on
Write Pheromone Reports: on
Record None Route Maps: on
Skip Result Logging: off
```

`Curve Config Id=None_v4` と `STseparated_successRoute_v3` を別バッチで実行する。
両方式で計18試行。等速ならシミュレーション約90分に画像出力時間が加わる。
保存先は `results/<Config ID>/<run ID>/checkpoint_tests/route_mid3_v1/step_<step数>/`。
各試行の経路図は `pheromone_trials/trial_01/` ～ `trial_03/` に保存される。
比較には完了マーカーのあるモデルの結果を使う。既存のseed 1試行は `route_review_v1` にある。
図の読み取り方と定性レビューの基準は[最終蓄積マップ比較](docs/experiments/small_2gate_route_map_visual_review_v1.md)を参照。
モデルごとの自動/手動選択の記録は、それぞれの `test_experiment.json` を参照する。

### 5-6. 同じ学習済みモデルでフェロモンの読み取りを比較

Config・モデル・試行seedを揃え、`Mask Pheromone Observations` のチェックを変えて推論する。
既存ST 3モデルの場合は `ml route review ST.unity` の50M、学習seed 4・8・5、各300秒×3試行を使う。
蓄積マップを両条件で比較するときは `Write Pheromone Reports` を両方オンにする。

| 読み取り | Mask Pheromone Observations | Evaluation Idの例 |
| --- | --- | --- |
| オン | オフ | `read_on_v1` |
| オフ | オン | `read_off_v1` |

学習曲線ランナーでは、条件ごとに別の `Evaluation Id` を指定する。
完了マーカーも切替を記録するため、同じIDで異なる設定の完了結果があれば停止する。

### 5-7. バッチ推論の終了をDiscordに通知する

`UnityProject` を用意した自動評価ジョブは、Unityを直接起動する代わりに `run_inference.py` から起動する。
第1引数にジョブのフォルダ、第2引数に評価ジョブの `-executeMethod` を指定する。
通知に必要な `requests` と `python-dotenv` が入っている既存のAnaconda `base` 環境を使う。

```powershell
conda run -n base --no-capture-output python -u run_inference.py results/next_inference_job NextInferenceJob.Run
```

ジョブが全試行の確認後に `completed.txt` を更新してUnityが正常終了すると「推論完了」を通知する。
実行途中で終了した場合は「推論中断」を通知する。ログとマーカーはジョブのフォルダに保存する。
通知には学習と同じ `rl-discord-bot/.env` の `RL_DISCORD_WEBHOOK` を使う。

## 6. 比較実験で固定するもの

完全タスク方式とサブタスク方式を比較する時は、少なくとも次をそろえる。

- 倉庫形状、棚数、入口/出口数、障害物生成の有無。
- エージェント数。
- 移動パラメータと報酬。
- PPO YAMLと学習ステップ数。
- フェロモンの分泌量、蒸発率、セルサイズ。
- Unity側の `environmentSeed`。
- ML-Agentsの `--seed`。
- テスト時の終了条件、試行回数、達成数またはシミュレーション時間、試行seed集合、
  安全タイムアウト、決定的推論のオン/オフ。

方式だけを変える比較では、Configを複製してフェロモン方式に関わる項目だけを変える。

Agent接触の新ルールを試す場合は、既存Configを上書きせず、Baseとフェロモン用に
それぞれ新しいConfigアセットとIDを作る。`Create > Warehouse > Experiment Config` で
**新規作成**したアセットの初期値は `Agent Count = 16`、`Agent Contact Stop Seconds = 1`、
`Penalty Agent Collision = -5`（各Agent）である。既存Configを**複製**した場合は旧値
`0`秒・`-1`もコピーされるので、接触ルールを変える実験ではこの2項目を確認する。
停止中は行動が移動へ反映されず、押し合い継続罰は発生しない。
`0` は旧ルールで、既存Configアセットはこの値のままにする。停止秒数と接触罰は比較前に
短時間のUnity推論で確認し、決定後に新しい版のConfigでBase/フェロモン双方を再学習する。
ONNXテストでは各runの学習記録からConfigを自動選択する。

## 7. よくある確認ポイント

| 症状 | 最初に見る場所 |
| --- | --- |
| 自動Config選択に失敗する | モデル名とrun IDが同じか、`results/<Config ID>/<run-id>/unity_experiment.json` または旧 `results/<run-id>/unity_experiment.json` があるか |
| 設定ハッシュ不一致で止まる | 学習後に同じConfig Assetを編集していないか。新しいv2 Assetを作る |
| 起動直後にエラー | `Use Experiment Config` がオンなのにAsset未指定ではないか |
| Agent Count調整後に停止する | `Agent Count` が1以上か、`Agent Prefab` が設定済みか、Robot Agentsに参照切れ・重複・別環境Agentがないか |
| 並列環境のConfig不一致で停止する | 全Env MLで同じConfigアセット・使用フラグ・run IDにする |
| 学習結果にJSONがない | Editor学習なら `Experiment Run Id` がrun IDと同じか |
| テストが始まらない | `Is Test Mode`、`Run On Play`、Models配列、Manager/Agent参照 |
| テスト後もPlayが止まらない | `Stop Play Mode When Finished`、Consoleのエラー、タイムアウト値 |
| ONNX読込時に観測数エラー | 学習ConfigとテストConfigの `Pheromone Observation Format` が同じか |
| 同じ結果が消えた | 同名モデルの出力先が上書きされていないか |

## 8. 現時点での命名例

```text
Config asset: TaskSeparated_v1
Config ID:    task_v1

Training run IDs:
wh_task_v1_s01
wh_task_v1_s02
wh_task_v1_s03

Test batch ID:
test_task_v1_s01
```

Config IDは「環境条件」、run ID末尾の `s01` などは「乱数seed」を表すようにすると、
フォルダ名だけでも対応関係を追いやすい。
