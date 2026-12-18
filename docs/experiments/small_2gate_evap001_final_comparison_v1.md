# 小型倉庫での蒸発率0.01の50M比較

2026-12-18。障害物なしの小型倉庫で、学習予算を50Mに揃え、フェロモンを使う2方式がフェロモンなしと比べて搬送数や接触数に差を生むかを評価する。

| 方式 | Config | 学習seed | 学習状況 |
| --- | --- | --- | --- |
| フェロモンなし | `None_v4` | 1～10 | 学習曲線用の既存モデル |
| 通過時蓄積、蒸発率0.01 | `STseparated_step_evap001` | 1～10 | バッチ起動済み |
| 完了時蓄積、蒸発率0.01 | `STseparated_successRoute_v3` | 1～10 | 学習曲線用の既存モデル |

## 学習条件

- 新Configは `STseparated_successRoute_v3` を複製した。アセット名とIDを除く値の差は `pheromoneDepositTiming` のみ。方式差には未完了経路の扱い、反復加算の回数、フェロモン追加報酬の頻度が含まれる。
- `Small_2Gate_12Shelves`、1環境16体、1 Playerあたり6環境、`--num-envs=2`。既存 `None_v4` と完了時蓄積の学習曲線に合わせて `warehouse_training_learning_curve.yaml` を使用する。
- `tr_step_evap001_seeds_01_10.txt` で順次学習する。run IDは `wh_small2Gate_curve_STseparated_step_evap001_01`～`_10`。専用Playerは `App/step_evap001/ML-warehouse.exe`。
- 最大50M step。100万stepごとにcheckpointを保存する。バッチの出力は `results/step_evap001_training_job/`、各runは `results/STseparated_step_evap001/`。

## 推論計画

全方式で50Mに最も近いcheckpointを、既存の学習曲線評価と同じ選択規則で選ぶ。各方式10モデルを同じUnity版で評価する。
推論は1環境16体、決定的推論、推論seed 1～5を各300シミュレーション秒、フェロモン入力のマスクはオフとする。
搬送完了数を各学習seedの5試行平均から集計し、学習seed間のばらつきと搬送1件あたりの接触も見る。
今回の通過時蓄積で推論するのは50M地点。既存の12地点の学習曲線とは用途を区別する。

Antigravityの指摘を受け、既存Configの内容を保持し、通過時と完了時で同じcheckpoint選択・実行条件を使う。

## 起動確認

12月18日01:58 JSTに専用Playerでバッチをバックグラウンド起動した（PID 18032）。
seed 1でUnity Player 2個の接続、`Small_2Gate_12Shelves`、1 Playerあたり6環境・各16体、正しいConfigとPPO設定、学習ステップの進行を確認した。
ログは `results/step_evap001_training_job/training.log`。バッチ終了後に進捗グラフを作り、既存の通知用PythonからDiscordに通知する。
