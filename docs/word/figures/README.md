# AROB 2027 掲載候補（2026-12-18）

[作業稿](../AROB2027_working.docx)の図番号で整理。図1・2・4は原稿から再圧縮せず抽出した。表はWordの編集可能な表を使う。

## 2026-12-21更新：蒸発率0.01の3方式比較

| 図 | ファイル | 用途 |
| --- | --- | --- |
| 3方式の12地点学習曲線、各8本 | [PNG](../../images/evap001_comparison/learning_curve_median8.png) ・ [SVG](../../images/evap001_comparison/learning_curve_median8.svg) | 作業稿のFig. 4 |
| 3方式の12地点学習曲線、各10本 | [PNG](../../images/evap001_comparison/learning_curve_all10.png) ・ [SVG](../../images/evap001_comparison/learning_curve_all10.svg) | Fig. 4の全seed版 |
| 12地点の平均搬送完了数、各10本 | [貼り付け用のWord表](all10_learning_curve_table.docx) ・ [元の集計CSV](../../experiments/data/evap001_comparison/checkpoint_summary.csv) | Table 3の全seed版。CSVでは `cohort=all10` |
| 50Mの個別モデルの搬送数、各10本 | [PNG](../../images/evap001_comparison/final_50m_all10.png) ・ [SVG](../../images/evap001_comparison/final_50m_all10.svg) | 学習seed間のばらつきの表示 |
| 12地点の搬送1件あたり接触数、各8本 | [PNG](../../images/evap001_comparison/contacts_per_task_median8.png) ・ [SVG](../../images/evap001_comparison/contacts_per_task_median8.svg) | ロボット間・棚・壁の接触を表示 |

**Learning curve, eight seeds per method.** Completed tasks per 300 s across 12 checkpoints. For each method, the eight training seeds closest to its median score at 50 million steps were retained at all checkpoints. Lines show means across training seeds, and shading indicates ±1 standard deviation. This subset was selected after evaluation at 50 million steps.

**Learning curve, all seeds.** Completed tasks per 300 s across 12 checkpoints. Lines show means across all ten training seeds per method, and shading indicates ±1 standard deviation. Each seed's value is its mean over five evaluation trials.

**各10本版の図注案**　Fig. 4 各方式の全10学習シードの学習曲線．各方策は300秒の推論5試行で評価した．線は学習シード間の平均，帯は±1標準偏差を示す．

**Final checkpoint.** Each small marker shows the mean number of tasks completed in five 300 s trials for one of ten training seeds. Diamonds and error bars indicate the method mean and ±1 standard deviation across seeds.

**Contacts per completed task.** Each point divides total contacts of the indicated type by total tasks completed across the 40 trials at that checkpoint and method. The eight training seeds per method were selected by their proximity to the method-specific median at 50 million steps and used at all checkpoints.

本文に入れる集計表と検定結果は[3方式の実験メモ](../../experiments/small_2gate_evap001_final_comparison_v1.md#2026-12-21-完了論文用の集計)を参照。上の図はWordへの挿入用素材。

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
| [旧2方式の学習曲線](fig3_learning_curve.png) | Noneと完了時0.01の12地点、中央値に近い各6学習seedの平均±1 SD | [SVG](fig3_learning_curve.svg)。新しい3方式版は上の一覧を参照 |
| [Fig. 4 入口1→棚5](fig4_route.png) | 各3モデル×3試行の最終蓄積域 | 色は痕跡が残った試行数。個体の軌跡や意図的な迂回は判別できない |

## 旧2方式の6/10 seed集計

[Table 2 搬送数・Table 3 接触数の元データ](../../experiments/small_2gate_learning_efficiency_v1.md)は各方式の50M中央値に近い6本を全12地点で固定した集計。50Mの搬送数差は全10本で+14.78件、選抜6本で+50.03件。掲載は各6本。50Mで事後選抜したことを明記し、全10本の結果も併記する。Fig. 3の画像は各6本に更新済み。Word作業稿のFig. 3と本文にも反映済み。選定はNoneが3・4・6・8・9・10、STが4・5・6・7・8・9。各地点の平均はTable 2の集計と一致。

**Fig. 3 caption**　Completed tasks per 300 s across 12 training checkpoints. For each method, we retained the six of ten training seeds closest to the method-specific median at 50 million steps and used the same six at every checkpoint. Lines show means across seeds and shading indicates ±1 SD.紙幅が厳しければTable 3を省き、50Mの搬送1件あたり接触数を本文に残す。

## 蓄積方式の比較表

| 候補 | 状態 | 反映内容 |
|---|---|---|
| [Table 2とFig. 4 蒸発率0.05](../../experiments/small_2gate_success_route_16_v1.md#table-2とfig-4の集計) | 20モデル・100試行を反映 | 平均搬送数、学習seed間のSD、搬送1件あたりの接触数を各10本で集計。Table 3の蓄積域は各3本の予備評価 |
| [0.01の3方式比較](../../experiments/small_2gate_evap001_final_comparison_v1.md) | 12地点を集計済み | None・完了時は既存評価を使用。全10本の比較と、中央値に近い各8本の図を掲載候補とする |

両比較が揃えば1表にまとめる。列は蒸発率、蓄積方式、搬送数（件/300秒、学習seed間の平均±SD）、搬送1件あたりの対エージェント・棚・壁接触数。各モデルの5試行平均を1標本とし、接触率は接触総数を搬送総数で割る。方式間では報酬頻度も異なるため、蓄積時期単独の効果とは解釈しない。
