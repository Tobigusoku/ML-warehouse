"""Exploratory significance tests using independent training runs as samples.

Welch two-sided tests: completed tasks at 10..50M, plus three contact/task
metrics at 50M. Holm correction covers all 12 inspected comparisons together.
Matched seed-number t-tests are reported separately as a sensitivity analysis.
"""
from __future__ import annotations

import argparse
import csv
import json
from pathlib import Path

import numpy as np
import scipy
from scipy import stats
import statsmodels
from statsmodels.stats.multitest import multipletests

from analyze_learning_curve import CONFIGS, ROOT, read_trials, summarize, require


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--results',type=Path,default=ROOT/'results')
    parser.add_argument('--trainer-seeds',default='1,2,3,4,5,6,7,8,9,10')
    args=parser.parse_args()
    seeds=tuple(int(s.strip()) for s in args.trainer_seeds.split(','))
    require(len(seeds)>=2 and len(set(seeds))==len(seeds),'Need distinct training seeds')
    trials=read_trials(args.results,seeds)
    summaries,_=summarize(trials,seeds)
    lookup={(r['config'],r['trainer_seed'],r['milestone_million']):r for r in summaries}
    tests=[]
    observations=[]
    specifications=[(m,'completed_tasks') for m in range(10,51,5)]
    specifications += [(50,f'{kind}_collisions_per_completed') for kind in ('agent','wall','shelf')]
    for million,metric in specifications:
        samples=[]
        for config in CONFIGS:
            values=[]
            for seed in seeds:
                row=lookup[(config,seed,million)]
                value=(row['mean_completed'] if metric=='completed_tasks' else
                       row[f"mean_{metric.split('_')[0]}_collisions"]/row['mean_completed'])
                require(np.isfinite(value),'Non-finite observation')
                values.append(value)
                observations.append(dict(config=config,trainer_seed=seed,milestone_million=million,
                                         metric=metric,value=value))
            samples.append(np.array(values,dtype=float))
        none,st=samples
        result=stats.ttest_ind(st,none,equal_var=False,alternative='two-sided')
        ci=result.confidence_interval(confidence_level=.95)
        paired=stats.ttest_rel(st,none,alternative='two-sided')
        tests.append(dict(milestone_million=million,metric=metric,n_per_group=len(seeds),
                          none_mean=none.mean(),st_mean=st.mean(),delta_st_minus_none=st.mean()-none.mean(),
                          welch_t=result.statistic,welch_df=result.df,p_raw=result.pvalue,
                          pointwise_ci95_low=ci.low,pointwise_ci95_high=ci.high,
                          paired_sensitivity_p_raw=paired.pvalue))
    reject,adjusted,_,_=multipletests([r['p_raw'] for r in tests],alpha=.05,method='holm')
    paired_reject,paired_adjusted,_,_=multipletests(
        [r['paired_sensitivity_p_raw'] for r in tests],alpha=.05,method='holm')
    for row,decision,p_value,paired_decision,paired_p in zip(tests,reject,adjusted,paired_reject,paired_adjusted):
        row.update(p_holm=float(p_value),reject_holm_005=bool(decision),
                   paired_sensitivity_p_holm=float(paired_p),
                   paired_sensitivity_reject_holm_005=bool(paired_decision))
    suffix='_seeds_'+'_'.join(f'{s:02d}' for s in seeds)
    output=args.results/f'learning_curve_analysis_v1{suffix}'
    output.mkdir(parents=True,exist_ok=True)
    for filename,rows in [('significance_tests.csv',tests),('significance_samples.csv',observations)]:
        with (output/filename).open('w',encoding='utf-8',newline='') as handle:
            writer=csv.DictWriter(handle,fieldnames=rows[0].keys())
            writer.writeheader();writer.writerows(rows)
    method=dict(scipy=scipy.__version__,statsmodels=statsmodels.__version__,
                test='Welch two-sided t-test',alpha=.05,sampling_unit='one training seed, averaged over five trial seeds',
                family='9 task-completion checkpoints + 3 contact/task metrics at 50M; all 12 together',
                correction='Holm',confidence_intervals='pointwise 95%, not multiplicity-adjusted',
                sensitivity='paired t-test by seed number, with separate Holm correction of its 12 tests',
                status='exploratory post hoc tests; no training run excluded',
                validated_trials=len(trials),trainer_seeds=seeds)
    (output/'significance_method.json').write_text(json.dumps(method,indent=2),encoding='utf-8')
    report=['# Exploratory significance tests','',
            f'{len(seeds)} training runs per method; each run averages five trial seeds.',
            'Two-sided Welch t-test. Holm correction across all 12 comparisons. Alpha = 0.05.',
            '95% confidence intervals below are pointwise, not multiplicity-adjusted.',
            'These are post hoc exploratory tests; no low-performing run is excluded.','',
            '| Step | Metric | ST − None | 95% CI | p | Holm p | Significant after Holm? |',
            '| ---: | --- | ---: | --- | ---: | ---: | --- |']
    for r in tests:
        report.append(f"| {r['milestone_million']}M | {r['metric']} | {r['delta_st_minus_none']:+.4f} | "
                      f"[{r['pointwise_ci95_low']:.4f}, {r['pointwise_ci95_high']:.4f}] | "
                      f"{r['p_raw']:.6f} | {r['p_holm']:.6f} | {r['reject_holm_005']} |")
        print(f"{r['milestone_million']:2}M {r['metric']}: p={r['p_raw']:.6f}, "
              f"Holm={r['p_holm']:.6f}, CI=[{r['pointwise_ci95_low']:.4f}, {r['pointwise_ci95_high']:.4f}], "
              f"paired Holm={r['paired_sensitivity_p_holm']:.6f}")
    report += ['', 'Methods: [SciPy Welch t-test](https://docs.scipy.org/doc/scipy/reference/generated/scipy.stats.ttest_ind.html), '
               '[statsmodels Holm correction](https://www.statsmodels.org/stable/generated/statsmodels.stats.multitest.multipletests.html).',
               'Paired seed-number sensitivity results are in the CSV. They are not used to choose a favorable test.',
               'Failure to reject a difference is not evidence of equivalence.','']
    (output/'significance_report.md').write_text('\n'.join(report),encoding='utf-8')
    print(f'Output: {output}')
    return 0


if __name__=='__main__':
    raise SystemExit(main())
