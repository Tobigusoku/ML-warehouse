# AROB 2027 掲載候補（2026-12-18）

[作業稿](../AROB2027_working.docx)の図番号で整理。図1・2・4は原稿から再圧縮せず抽出した。表はWordの編集可能な表を使う。

## 蓄積方式の比較図（Fig. 2の直後に挿入予定）

[Word用SVG](deposit_timing.svg) · [PNG](deposit_timing.png) ／ 1段幅81 mm

![蓄積方式の比較](deposit_timing.png)

**Caption**　Pheromone deposition during a single delivery. (a) The agent updates the corresponding shared map at each step. (b) The agent records visited cells locally and updates both maps only upon reaching the exit, once per distinct cell in each phase. Symbols indicate deposit status, not pheromone concentration.

未完了の場合、(a) では途中までの書き込みが発生し、(b) ではその搬送による書き込みはない。図は報酬の付与時点を示さない。

## 既存の図

| 図 | 役割 | 掲載時の注意 |
|---|---|---|
| [Fig. 1 搬送タスク](fig1_task.png) | 入口→棚→出口の説明 | 概念図として掲載 |
| [Fig. 2 マップの共有単位](fig2_maps.png) | 全タスクとサブタスクの違い | 実験対象はサブタスク分割。蓄積タイミングとは別の設計要素 |
| [Fig. 3 学習曲線](fig3_learning_curve.png) | Noneと完了時0.01の12地点、中央値に近い各6学習seedの平均±1 SD | [SVG](fig3_learning_curve.svg)。通過時は50Mのみ評価予定のため曲線に足さない |
| [Fig. 4 入口1→棚5](fig4_route.png) | 各3モデル×3試行の最終蓄積域 | 色は痕跡が残った試行数。個体の軌跡や意図的な迂回は判別できない |

## 掲載する6/10 seedの比較

[Table 2 搬送数・Table 3 接触数の元データ](../../experiments/small_2gate_learning_efficiency_v1.md)は各方式の50M中央値に近い6本を全12地点で固定した集計。50Mの搬送数差は全10本で+14.78件、選抜6本で+50.03件。掲載は各6本。50Mで事後選抜したことを明記し、全10本の結果も併記する。Fig. 3の画像は各6本に更新済み。Word作業稿のFig. 3と本文にも反映済み。選定はNoneが3・4・6・8・9・10、STが4・5・6・7・8・9。各地点の平均はTable 2の集計と一致。

**Fig. 3 caption**　Completed tasks per 300 s across 12 training checkpoints. For each method, we retained the six of ten training seeds closest to the method-specific median at 50 million steps and used the same six at every checkpoint. Lines show means across seeds and shading indicates ±1 SD.紙幅が厳しければTable 3を省き、50Mの搬送1件あたり接触数を本文に残す。

## 更新する表

| 候補 | 状態 | 反映内容 |
|---|---|---|
| Table 1 蒸発率0.05 | 20モデル100試行完了、再集計待ち | 現稿の各3本を各10本に差し替え、本文の平均・標準偏差と考察も更新 |
| [50Mの3方式比較](../../experiments/small_2gate_evap001_final_comparison_v1.md) | 通過時0.01の学習と3方式の統一評価待ち | None・通過時0.01・完了時0.01を各10本で比較。旧曲線の50M値は転記しない |

両比較が揃えば1表にまとめる。列は蒸発率、蓄積方式、搬送数（件/300秒、学習seed間の平均±SD）、搬送1件あたりの対エージェント・棚・壁接触数。各モデルの5試行平均を1標本とし、接触率は接触総数を搬送総数で割る。方式間では報酬頻度も異なるため、蓄積時期単独の効果とは解釈しない。
