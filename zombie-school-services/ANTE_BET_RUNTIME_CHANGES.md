# Ante Bet Multiplier (Module-Only Simulation)

The game supports two bet multipliers: `Multiplier` (normal) and Ante Bet (ante on via `AnteBetConfig`). The strategy file uses `mode="0"` (ante off) or `mode="1"` (ante on) per event.

**Payout vs charge (important):**
- **BaseWager** is never scaled. It is used for paytable/win calculation (game config must use `PayoutType: "BaseBet"`). So **WinAmount = PaytableMultiplier × BaseBet** — same as normal mode.
- **TotalWager** (and **EventWager**) are scaled when ante is on. So **balance deduction = TotalWager** (e.g. 5× base). Ante increases cost and bonus trigger probability only; it does **not** increase payout per winning combination.

**Implementation:** When `mode = 1`, the **module** scales only **TotalWager** and **Financials.EventWager** in `OnEventStart` (by `AnteBetConfig.Multiplier / Bet.Multiplier`). **BaseWager** is left unchanged so the engine’s payout logic (using `PayoutType.BaseBet`) yields the same win per line as normal mode.

---

## Where to toggle ON/OFF

Edit the strategy file used by the game (e.g. **`module/src/Game/Strategy/DefaultBet.strategy`**):

- **Ante OFF (normal 20×):**  
  `<Event type="Spin" bet="Default" mode="0"/>`
- **Ante ON (simulated 40×):**  
  `<Event type="Spin" bet="Default" mode="1"/>`

Change `mode="0"` to `mode="1"` to turn ante on; change back to `mode="0"` to turn it off. Rebuild/reload the module and ensure the engine loads the updated strategy (restart or reload config as needed).

---

## How to verify it’s working

1. **Same bet, different mode**
   - Run a spin with **mode="0"**: note `<Bet ... total="400" ... />` (example: base 20 × multiplier 20 = 400).
   - Run a spin with **mode="1"** (same chip/numChips): `<Bet ... total="800" ... />` (same base scaled by 2 → 20×20×2 = 800). So **total doubles** when ante is on.

2. **Debug output**
   - In Debug builds, when ante is applied you’ll see:  
     `[AnteBetAdjustment] AnteMode=ON, Factor=2.0, TotalWager 400 -> 800`  
   - If you never see this line when using `mode="1"`, the strategy/mode may not be loaded or the event type may not be Spin/Purchase.

3. **Response XML**
   - `multiplier` stays `"20"` in both cases. Only `total` (and wager/financials) increase when ante is on.

---

## Default vs MaxBet strategy and game multiplier

The platform (Veyron) builds the **NumChips** list by scaling `MinNumChips` and `MaxNumChips` with the game’s **Bet.Multiplier** (from the math file). So when you change the multiplier (e.g. 50 → 100), the “max” (chip×num) can shrink and **total for MaxBet can stay the same** while Default scales (e.g. 1000 → 2000).

To make **MaxBet scale with the multiplier** like Default (e.g. 50 → 1000, 100 → 2000), the test harness **BetSettings** should use **MinNumChips = MaxNumChips** (e.g. both **50**). Then the scaled NumChips list has a single level, so Default and Max use the same (chip, num) and both totals scale with the multiplier. See **TestHarnessVeyronConfig.json** `BetSettings`: `MinNumChips` and `MaxNumChips` are set to **50** for this behavior. If you need a distinct higher “max” level that still scales, you’d need a platform change (no scaling of NumChips for the max level).

---

- **Config:** `Logic.AnteBetConfig` (Enable, Multiplier, ante reel sets). `Bet.Multiplier` is the normal multiplier. Paytable must use **`PayoutType: "BaseBet"`** so wins are based on base bet.
- **Module:** `AnteBetAdjustment` in `OnEventStart` scales only **TotalWager** (Bet and LastRealWager) and **Financials.EventWager** when ante is on; **BaseWager** is left unchanged for paytable/win calculation.

---

## Configuring the ante multiplier (2x, 3x, 4x, …)

The **scale factor** is **AnteBetConfig.Multiplier ÷ Bet.Multiplier** from the game config (e.g. **`module/src/Game/Data/104463.json`**).

In **`Logic.AnteBetConfig`** set:

- **`Enable`** – true to enable ante bet (and use `ModeItems` + strategy `mode`).
- **`Multiplier`** – effective multiplier when ante is on. Total wager is scaled by **AnteBetConfig.Multiplier / Bet.Multiplier** (base wager is not scaled; paytable uses base).

| Multiplier | AnteBetMultiplier | Effect when ante ON |
|------------|-------------------|----------------------|
| 20         | 40                | 2× (400 → 800)      |
| 20         | 60                | 3× (400 → 1200)     |
| 20         | 80                | 4×                  |
| 20         | 100               | 5×                  |

Example for **3×** in `104463.json` (under `Logic`):

```json
"AnteBetConfig": {
  "Enable": true,
  "Multiplier": 60,
  "AnteReelSetNames": [ "ReelSet8", "ReelSet9" ],
  "AnteReelSetWeights": [ 50, 50 ]
}
```

With `Bet.Multiplier": 20`, factor = 60/20 = 3×. Ensure **PayTables** use **`PayoutType`: `"BaseBet"`** so wins are based on base bet, not total wager.

**Important:** The ante factor is read once when the game loads (`ConfigureLogic`). After changing `AnteBetConfig.Multiplier` in the JSON you must **restart** so the module loads the new config.

**Base vs total:** When ante is on we scale only **total** (charge). **Base** stays the original (e.g. 20) so paytable wins use base bet. Example: base=20, total=100 normal → ante 5×: base=20, total=500. Win = paytable × 20 (same as normal); deduction = 500.

**Note:** The XML response will still show `multiplier="20"`. If the UI must show 40 when ante is on, use `displayMultiplier = TotalWager / OriginalBaseWager` client-side (or derive from the scaled TotalWager and factor).
