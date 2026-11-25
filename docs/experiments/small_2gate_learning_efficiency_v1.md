# 狭い2ゲート倉庫の学習効率比較 v1

記録日: 2026-11-19

## 目的・仮説

- 目的: フェロモンなしと成功経路のみ分泌の学習進行を同じstepで比較する。
- 仮説: STが序盤のタスク達成を早める可能性がある。報酬曲線だけで結論を出さず、
  同じ途中stepの方策を固定条件で推論して確かめる。

## 固定条件と計画

- `None_v4` 対 `STseparated_successRoute_v3`。両ConfigはID・名前と
  `pheromoneMode` 以外のアセット値が一致する。環境は `Small_2Gate_12Shelves`、16Agent。
- `tr_learning_curve.txt` で各条件trainer seed 1、2、3を逐次学習する。run IDは
  `wh_small2Gate_curve_None_v4_01`～`03` と
  `wh_small2Gate_curve_STseparated_successRoute_v3_01`～`03`。
- `warehouse_training_learning_curve.yaml` のPPO設定と最大5,000万stepは通常YAMLと同じ。
  `checkpoint_interval` を100万step、`keep_checkpoints` を55に変更し、途中モデルを保持する。
  ML-Agentsのsummaryは1万step間隔、`--num-envs=2`。
- 推論評価は同一stepの途中モデルに対して同じtrial seed集合と試行時間を用いる。
  完了搬送数、Agent接触、棚接触、報酬曲線、達成イベント曲線を比較する。
  各途中モデルの推論方法と集計は学習後に確定する。

## 実行状況

- 設定ファイルとConfigカタログを準備した。2026-11-19に専用Player
  `App/learning_curve/ML-warehouse.exe` をビルドし、Unityの終了コード0と出力ファイルを確認した。
  `python tr.py tr_learning_curve.txt --dry-run` で6 runのID、seed、保存先を確認した。
- ユーザーが学習を実行した。2026-11-20のファイル確認時点で6 runとも最終checkpointは
  5,000万step以上。各runの `run_logs/training_status.json` に51個のcheckpointがあり、
  `WarehouseRobot/` に対応するONNXがある。推論結果と曲線の解析は未実施。
- 306個の途中ONNXを `export_learning_curve_checkpoints.py` で
  `Assets/Models/<run ID>/` にコピーした。ファイル名にはrun IDと実際のstep数を含めた。
  元データのONNXと`.pt`は `results/` に保持した。
- 2026-11-20、全306個を推論する代わりに各runの1・2・5・10・20・35・50百万stepに
  最も近い7 checkpointを選ぶ計画にした。計42モデル、各300シミュレーション秒×5 trial seed。
  `ml learning curve test.unity` の専用ランナーがConfigごとに21モデルを自動選択し、
  モデル別に結果を保存する。隔離したUnity Editorで両Configの選択数、
  各1モデル・1シミュレーション秒の試行終了を検証した。None側はCSV/JSON保存と
  同じ条件での再起動時に完了済みモデルをスキップすることも確認した。
  正式な300秒×5試行と結果解析は未実施。

## 解釈上の注意

- trainer seedをそろえてもUnity側の乱数呼出順は方策によって変わり、完全に同じ
  軌跡条件にはならない。
- 最終checkpointだけでは学習初期の差や過学習を判定できない。
- 途中モデルの保持だけでは学習効率の改善を示せない。固定条件での推論比較が必要。

## 2026-11-22: 途中checkpointの固定時間推論

### データと集計方法

- `learning_curve_v1` の評価は2 Config × 3 trainer seed × 7 checkpoint × 5 trial seed、
  計210試行を完了した。各試行の `stop_reason` は `simulation_duration_target`、
  記録時間は300シミュレーション秒。16Agent、1テスト環境、決定的推論、
  trial seed 1～5で、学習記録とテスト時Config・環境Presetの一致を確認した。
- 元データは `results/<Config ID>/<run ID>/checkpoint_tests/learning_curve_v1/<model name>/`。
  `run ID` は上記6件。各checkpointは目標stepの50万以内にあり、
  実際のstep数は `seed_summary.csv` とモデル名で確認できる。
- `python analyze_learning_curve.py` で全試行を検証し、
  `results/learning_curve_analysis_v1/` に `trials.csv`、`seed_summary.csv`、
  `config_summary.csv` を出力した。各trainer seedの5試行を先に平均し、
  その3値をConfig平均にした。試行15件を独立した学習例として扱わない。

![学習stepごとの完了搬送数とseed別のST−None差](../images/small_2gate_learning_curve_v1.png)

### 観察された事実

各値は300シミュレーション秒の完了搬送数。表の差はST−Noneである。

| checkpoint目標 | None平均 | ST平均 | 差 |
| ---: | ---: | ---: | ---: |
| 1M | 11.5 | 9.5 | −2.0 |
| 2M | 4.7 | 10.5 | +5.9 |
| 5M | 29.4 | 34.0 | +4.6 |
| 10M | 36.0 | 61.2 | +25.2 |
| 20M | 89.8 | 99.3 | +9.5 |
| 35M | 165.0 | 189.3 | +24.3 |
| 50M | 211.1 | 210.4 | −0.7 |

50Mでの各trainer seedの5試行平均を示す。接触/完了は、各seedの5試行で
Agent接触合計を完了数合計で割った値である。

| trainer seed | None完了 | ST完了 | None Agent接触/完了 | ST Agent接触/完了 |
| ---: | ---: | ---: | ---: | ---: |
| 1 | 288.4 | 151.2 | 1.045 | 0.753 |
| 2 | 99.8 | 177.4 | 1.246 | 1.073 |
| 3 | 245.2 | 302.6 | 1.234 | 0.846 |

- 50MのConfig平均完了数はNone 211.1、ST 210.4でほぼ同じ。
  seed別の優劣は一致せず、Noneは99.8～288.4、STは151.2～302.6と幅がある。
- 50MのAgent接触数はNone 242.8、ST 186.7 / 試行。
  Agent接触/完了はseed別比率の平均でNone 1.175、ST 0.891。
  同じtrainer seed番号で比べると、3件ともSTの比率が低い。
  35Mでも1.486対1.018で、3件ともSTが低い。
- 50Mの壁接触はNone 59.5、ST 79.4 / 試行でSTが多い。
  棚接触はNone 900.3、ST 762.3 / 試行でSTが少ない。

### 解釈・限界

- 今回の7地点ではSTの中間stepの平均完了数が多い地点があるが、
  50Mの最終平均に改善はない。学習効率の改善は示唆にとどまり、
  trainer seed 3件の大きなばらつきから一貫した改善とは結論しない。
- Agent接触/完了の低下は35Mと50Mで3 trainer seedに共通する観察だが、
  壁接触は増えている。経路の混雑回避、搬送所要時間、迂回の有効性は
  この集計だけでは分からない。
- `None_v4` とSTはConfig上の `pheromoneMode` 以外は一致するが、
  フェロモン観測とフェロモン報酬の有無が同時に変わる。
  この比較だけでどちらの寄与か分離できない。
  報酬曲線も報酬設計が異なるため、両方式の絶対値を学習効率の主指標にしない。
- 同番号のtrainer seedやtrial seedを対応させて表示したが、方策によって
  Unityの乱数呼出順や軌跡が変わる。seed別の差を完全な同条件軌跡の差とは解釈しない。

### 次の確認

今回の結果から主張を強めるなら、中間stepの評価点を増やすかtrainer seedを追加する。
経路差については、搬送タスク単位の軌跡・所要時間・通路利用を記録し、
Agent接触の減少が有効な迂回によるものかを確かめる。

## 2026-11-23: 学習seed追加と到達stepの評価計画

既存の3 trainer seedでは、平均完了数に中間stepのST優位が見える一方、
seed別のばらつきが大きい。次は同じ2 Config・PPO・Player・評価条件で
trainer seed 4、5を各方式に追加する。`tr_learning_curve_seeds_04_05.txt` は
既存runと異なるIDの4 runだけを指定する。学習・推論は未実施。

**事前に固定する集計:** 主な表示は各stepのseed別完了数と5 seed平均。
補助指標として、各trainer seedについて「5 trial seedの平均完了数が
300シミュレーション秒あたり150件に初めて達した、評価済みcheckpointのstep」を記録する。
50Mまで未到達なら `>50M` と明記し、到達したseedだけの平均で方式を比べない。
200件・210件は参考閾値とする。閾値は既存3 seedの結果を見て選んだ探索的な指標なので、
追加2 seedを完全な独立検証とは呼ばない。checkpoint間の到達時点は補間しない。

既存3 seedの初回到達checkpointは以下。`>50M` は50Mまでの評価点で未到達を表す。

| 閾値 | None seed 1/2/3 | 成功経路ST seed 1/2/3 |
| ---: | --- | --- |
| 150件 | 35M / >50M / 35M | 50M / 35M / 35M |
| 200件 | 50M / >50M / 50M | >50M / 35M / 35M |
| 210件 | 50M / >50M / 50M | >50M / >50M / 35M |

150件ではSTは3 seedとも到達したが、同じseed番号で比較すると
seed 1はSTが遅く、seed 2はNoneが未到達、seed 3は同じ35Mである。
この粗い評価点だけから一貫した到達step短縮は言えない。
`analyze_learning_curve.py` の `threshold_summary.csv` に個々の到達stepを保存する。

通常STとの学習曲線比較は今回の追加seedの対象外にする。既存の
`STseparated_v6` と `STseparated_successRoute_v2` は蒸発率0.05を揃えた
最終モデル比較を実施済みで、平均完了数278.9対218.3だった。
詳細は[毎ステップ対成功経路の比較](small_2gate_success_route_16_v1.md)。
今回の成功経路 `v3` は蒸発率0.01なので、通常ST `v6` との比較では
分泌方式と蒸発率が同時に変わる。分泌方式の学習効率差を直接調べるには
対応した通常STの再学習と途中モデル評価が別途必要である。

## 2026-11-25: trainer seed 4・5の学習完了

`None_v4` の `wh_small2Gate_curve_None_v4_04`・`_05`、
`STseparated_successRoute_v3` の
`wh_small2Gate_curve_STseparated_successRoute_v3_04`・`_05` は、
いずれも最終checkpointが50M step以上。4 runの学習記録でConfig IDと
trainer seed 4・5が一致し、各51 checkpoint ONNXがあることを確認した。
`export_learning_curve_checkpoints.py --settings tr_learning_curve_seeds_04_05.txt` で
計204 ONNXを `Assets/Models/<run ID>/` にコピーした。追加seedの固定時間推論は未実施。

### 150件到達stepの追加評価（未実施）

既存の7地点は20Mから35Mまで15M空いており、この区間で150件に達した
runの到達stepを細かく区別できない。学習seed 4・5の固定時間推論では、
両Configともtrainer seed 1～5について、元の7地点に25M・30Mを加えた
9地点を同じ300秒×5 trial seedで評価する。既存のseed 1～3・7地点は
同じ `learning_curve_v1` の完了済み結果をスキップする。新規評価は
各Config 24モデル（新seedの7地点×2と中間2地点×5）、計48モデル。

既存のST seed 1は35Mで111.2件、50Mで151.2件なので、
このrunだけ40M・45Mも追加評価する。seed 4・5で35M時点の完了数が
150件未満、50M時点が150件以上のrunが見つかれば、同様に40M・45Mを追加する。
どのcheckpointも同じ評価設定と
`Evaluation Id=learning_curve_v1` を使う。

追加地点は閾値付近を見てから選ぶ探索的評価である。5試行平均が
一時的に150件を超えて後で下がることもあるため、初回到達stepと
その後の完了数を併記し、安定した到達とは区別する。
`analyze_learning_curve.py` は追加地点をrun別に読み込み、全seedが揃った
地点だけConfig平均にも加える。

### 2026-11-25: 実行中の推論設定

Unity Sceneに保存された選択はtrainer seed 1～5、checkpoint目標
10・15・20・25・30・35・40・45・50M。None側で追加地点の試行が進行中。
これは上記の25M・30Mだけを加える計画より広い探索的評価である。
既存seed 1～3の1・2・5Mは評価済みだが、新seed 4・5の1・2・5Mは
このバッチには入らない。150件到達stepは10M以降の共通9地点で比較し、
5 seed平均の学習曲線も共通地点のみを使う。1・2・5Mの5 seed比較が必要なら
新seed 4・5だけを別途評価する。正式な追加結果は推論完了後に記録する。
