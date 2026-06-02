# Free Spin Test Data

Testdata for the free spins feature: **4+ Scatter → 10 free spins** (base game), **3+ Scatter → +5 free spins** (re-trigger in Free Spins).

| File | Purpose |
|------|--------|
| **triggerMoreThan4.testdata** | One BaseGame spin with **more than 4** Scatter (5 or 6) → triggers 10 free spins. Use to verify initial trigger with 5+ scatters. |
| **triggerThenRetrigger.testdata** | (1) BaseGame spin with 4+ Scatter → 10 free spins; (2) one FreeSpins spin; (3) one FreeSpins spin with **3+ Scatter** → awards 5 additional free spins (re-trigger). |

**Seeds:** The exact symbol layout depends on your reel strips. If the display doesn’t show the expected scatter count, adjust the `seed` values in the testdata so that:
- BaseGame (ReelSet1): 4, 5, or 6 Scatter for trigger.
- FreeSpins (ReelSet5): 3+ Scatter for re-trigger.

Set `TestDataFileName` in your test harness to e.g. `TestData/freespin/triggerMoreThan4.testdata` or `TestData/freespin/triggerThenRetrigger.testdata`.
