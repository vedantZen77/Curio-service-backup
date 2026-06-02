# Cluster Payout Test Data

This folder contains `.testdata` files for **cluster-based payout** integration testing. Each file targets a specific scenario. Use them with the test harness by setting `TestDataFileName` to the chosen file (e.g. `TestData/cluster/exactThreshold.testdata`).

## Seed format

- Display is **ReelSet1** (6 columns × 5 rows) unless noted.
- Seed format: one group per reel, `stripIndex,length` (e.g. `0,5|0,5|0,5|0,5|0,5|0,5`).
- The **actual symbol layout** depends on the reel strips in `104463.json`. The comments describe the **intended scenario**; you may need to adjust seeds to match your reel strip data so that symbol counts match the scenario (e.g. 8 of High1, 11 of High1).

## Scenarios

| File | Scenario | Expected behaviour |
|------|----------|--------------------|
| **noWin.testdata** | No cluster win | No symbol has 8+; total win from cluster = 0. |
| **belowLowestTier.testdata** | Below lowest tier | 7 of a symbol; no cluster win (threshold 8). |
| **exactThreshold.testdata** | Exact minimum | Exactly 8 of one symbol → one cluster win at 8–9 tier (e.g. $20). |
| **aboveThreshold.testdata** | Above minimum | 9 of one symbol → same 8–9 tier. |
| **tieredMid.testdata** | Mid tier | 10–11 of one symbol → 10–11 tier (e.g. $50). |
| **tieredHigh.testdata** | Highest tier | 12+ of one symbol → 12+ tier (e.g. $100). |
| **onePerSymbol.testdata** | One payout per symbol | 15 of one symbol → single win at 12+ tier, not multiple. |
| **multipleSymbols.testdata** | Multiple symbols win | 8+ High1 and 8+ High2 → two cluster wins. |
| **onlyQualifyingSymbol.testdata** | Only qualifying symbol | High1 ≥ 8 wins; High2 &lt; 8 does not. |
| **correctTierPerSymbol.testdata** | Correct tier per symbol | High1 12 → 12+ tier; High2 9 → 8–9 tier. |
| **scatterAndCluster.testdata** | Scatter + cluster | Scatter win (e.g. 4+ Scatter) and cluster win(s) in same spin. |
| **wildExcluded.testdata** | Wilds not counted | Only native symbols count; 8 High1 + wilds = 8, qualifies. |
| **clusterCascade.testdata** | Cluster then cascade | Cluster win (Collapse=true), then tumble with collapse seed. |

## How to run

1. In your test harness config (e.g. `TestHarnessConfig.json`), set:
   - `EnableTestData`: `true`
   - `TestDataFileName`: `TestData/cluster/<scenario>.testdata`
2. Run the game and confirm the result matches the scenario table (e.g. cluster win amount, scatter+cluster, cascade after cluster).

## Unit tests

For deterministic unit tests of cluster logic (no reel strips), see **Game.Tests**: `ClusterMatcherTests` and `ClusterPayoutProcessorTests`. Documentation: `docs/CLUSTER_PAYOUT_TESTCASES.md`.
