#!/usr/bin/env python3
"""
Generate a single reel strip from symbol percentages or weights.

HOW TO USE (no CLI needed):
1. Edit the CONFIG section below:
   - MODE: "percentages" or "weights"
   - REEL_LENGTH: total number of symbols in the reel
   - If MODE == "percentages": fill SYMBOL_PERCENTAGES
   - If MODE == "weights":     fill SYMBOL_WEIGHTS
   - (Optional) OUTPUT_FILE, SEED
2. From the project root, run:
       python scripts/generate_reel_by_distribution.py
3. Copy the generated reel from the console (or from OUTPUT_FILE if set)
   into your `Symbols` array in the game JSON.
"""

from __future__ import annotations

from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from random import Random
from typing import Dict, List, Tuple


HEAVY_SYMBOLS = {"Wild", "Scatter", "SuperScatter"}


# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

# Toggle: "percentages" or "weights"
MODE = "weights"  # or "percentages"

# Total number of symbols in the generated reel
REEL_LENGTH = 130

# When MODE == "percentages": target percentage for each symbol (0-100)
SYMBOL_PERCENTAGES: Dict[str, float] = {
    # Example (similar style to your New count file, but as percentages):
    # "Low1": 25.0,
    # "Low2": 16.0,
    # "Low3": 16.0,
    # "Low4": 16.0,
    # "Low5": 16.0,
    # "Low6": 15.0,
    # "High1": 3.0,
    # "High2": 2.0,
    # ...
}

# When MODE == "weights": relative weights for each symbol (any positive numbers)
SYMBOL_WEIGHTS: Dict[str, float] = {
    # Example (weights, not percentages):
    # "Low1": 23,
    # "Low2": 16,
    # "Low3": 16,
    # "Low4": 16,
    # "Low5": 16,
    # "Low6": 15,
    # "High1": 3,
    # "High2": 2,
    # ...
    "Low1": 20,
    "Low2": 20,
    "Low3": 20,
    "Low4": 20,
    "Low5": 20,
    "Low6": 18,
    "High1": 2,
    "High2": 2,
    "High3": 2,
    "High4": 1,
    "High5": 1,
    "Scatter": 3,
    "Wild": 1,
}

# Optional: where to save the reel as JSON list.
# If None, the script will auto-save to: scripts/Data/reel_<seed>_<length>.json
OUTPUT_FILE: Path | None = None  # e.g. Path("src/Game/Data/generated_reel1.json")

# Optional: random seed. None = different every run; int = reproducible.
SEED: int | None = 1607  # reelset, reel, iterationx2


# ============================================================================
# END CONFIGURATION
# ============================================================================


@dataclass
class ReelResult:
  symbols: List[str]
  counts: Counter


def arrange_reel_with_spacing(counts: Dict[str, int], min_gap: int, rng: Random) -> List[str]:
  """
  Arrange symbols so that heavy symbols are at least `min_gap` apart.

  - `counts` is a symbol -> count dict (total must equal desired length).
  - Heavy symbols are defined in HEAVY_SYMBOLS.
  - Non-heavy symbols are used to fill remaining slots.
  """
  total_length = sum(counts.values())
  if total_length <= 0:
    return []

  # Separate heavy and non-heavy symbols
  heavy_counts = {s: c for s, c in counts.items() if s in HEAVY_SYMBOLS and c > 0}
  non_heavy_counts = {s: c for s, c in counts.items() if s not in HEAVY_SYMBOLS and c > 0}

  total_heavy = sum(heavy_counts.values())

  # If no heavy symbols, just build list and shuffle
  if total_heavy == 0:
    symbols: List[str] = []
    for sym, c in non_heavy_counts.items():
      symbols.extend([sym] * c)
    rng.shuffle(symbols)
    return symbols

  # Feasibility check: (total_heavy - 1) * min_gap <= total_length - 1
  if (total_heavy - 1) * min_gap > max(0, total_length - 1):
    raise ValueError(
        f"Cannot place {total_heavy} heavy symbols with gap {min_gap} "
        f"in reel of length {total_length}. "
        f"Reduce heavy counts or reel length."
    )

  # Build and shuffle flat list of heavy symbols
  heavy_list: List[str] = []
  for sym, c in heavy_counts.items():
    heavy_list.extend([sym] * c)
  rng.shuffle(heavy_list)

  # Choose positions for heavy symbols, ensuring at least min_gap apart
  positions: List[int] = []
  pos = -min_gap
  for i in range(total_heavy):
    remaining = total_heavy - i
    min_pos = pos + min_gap
    max_pos = total_length - (remaining - 1) * min_gap - 1
    if min_pos > max_pos:
      raise ValueError(
          "Failed to place heavy symbols with required spacing; "
          "try reducing heavy counts or gap."
      )
    chosen = rng.randint(min_pos, max_pos)
    positions.append(chosen)
    pos = chosen

  # Initialize reel with None and place heavy symbols
  reel: List[str] = [None] * total_length  # type: ignore
  for sym, p in zip(heavy_list, positions):
    reel[p] = sym

  # Build flat list of non-heavy symbols
  non_heavy_list: List[str] = []
  for sym, c in non_heavy_counts.items():
    non_heavy_list.extend([sym] * c)
  rng.shuffle(non_heavy_list)

  # Fill remaining positions with non-heavy symbols
  it = iter(non_heavy_list)
  for idx in range(total_length):
    if reel[idx] is None:
      try:
        reel[idx] = next(it)
      except StopIteration:
        # No more non-heavy symbols; this should not normally happen
        reel[idx] = ""

  # Final safety: replace any remaining None or empty with the most common non-heavy
  if any(sym is None or sym == "" for sym in reel):
    fallback = None
    if non_heavy_counts:
      fallback = max(non_heavy_counts.items(), key=lambda x: x[1])[0]
    else:
      # If no non-heavy symbols, fallback to first heavy (already spaced)
      fallback = next(iter(heavy_counts.keys()))
    reel = [fallback if (sym is None or sym == "") else sym for sym in reel]

  return reel


def generate_reel_from_percentages(
    length: int, percentages: Dict[str, float], rng: Random
) -> ReelResult:
  if not percentages:
    raise ValueError("SYMBOL_PERCENTAGES is empty; please configure it.")

  total_pct = sum(percentages.values())
  if total_pct <= 0:
    raise ValueError("Sum of SYMBOL_PERCENTAGES must be > 0.")

  # Normalize percentages to sum to 100 for safety
  norm_percentages: Dict[str, float] = {}
  for sym, pct in percentages.items():
    norm_percentages[sym] = (pct / total_pct) * 100.0

  # Compute ideal float counts and keep fractional remainders
  float_counts: Dict[str, float] = {
      sym: length * pct / 100.0 for sym, pct in norm_percentages.items()
  }
  # Use round() so small target shares (e.g., 0.9) can still get 1 symbol
  base_counts: Dict[str, int] = {sym: int(round(count)) for sym, count in float_counts.items()}
  remainders: List[Tuple[str, float]] = [
      (sym, float_counts[sym] - base_counts[sym]) for sym in percentages.keys()
  ]

  current_total = sum(base_counts.values())
  diff = length - current_total

  # Distribute remaining positions to symbols with largest remainders
  # (or remove from smallest remainders if diff < 0), but NEVER touch heavy symbols.
  if diff != 0:
    # Work only on non-heavy symbols so heavy counts stay exact
    non_heavy_remainders = [
        (sym, rem)
        for sym, rem in remainders
        if sym not in HEAVY_SYMBOLS
    ]
    if not non_heavy_remainders:
      raise ValueError(
          "Cannot adjust reel length without modifying heavy symbols; "
          "please adjust percentages or include non-heavy symbols."
      )

    remainders_sorted = sorted(
        non_heavy_remainders, key=lambda x: x[1], reverse=(diff > 0)
    )
    idx = 0
    step = 1 if diff > 0 else -1
    while diff != 0 and remainders_sorted:
      sym, _ = remainders_sorted[idx % len(remainders_sorted)]
      new_val = base_counts[sym] + step
      if new_val >= 0:
        base_counts[sym] = new_val
        diff -= step
      idx += 1

  # At this point, base_counts must sum exactly to length
  if sum(base_counts.values()) != length:
    raise ValueError(
        "Internal error: counts do not sum to reel length after adjustment."
    )

  # Arrange symbols with heavy symbol spacing
  symbols = arrange_reel_with_spacing(base_counts, min_gap=9, rng=rng)
  counts = Counter(symbols)
  return ReelResult(symbols=symbols, counts=counts)


def generate_reel_from_weights(
    length: int, weights: Dict[str, float], rng: Random
) -> ReelResult:
  """
  Generate a reel where counts are proportional to integer weights.

  Logic:
    - Let total_w = sum(weights)
    - Ideal count for symbol s is: length * w_s / total_w
    - Start with floor of each, then distribute leftover positions to
      symbols with largest fractional remainders.
    - Finally shuffle for randomness.
  """
  if not weights:
    raise ValueError("SYMBOL_WEIGHTS is empty; please configure it.")

  # Filter out non-positive weights
  valid_items = [(sym, w) for sym, w in weights.items() if w > 0]
  if not valid_items:
    raise ValueError("All SYMBOL_WEIGHTS are <= 0; please configure positive weights.")

  total_w = sum(w for _, w in valid_items)
  if total_w <= 0:
    raise ValueError("Sum of SYMBOL_WEIGHTS must be > 0.")

  # Compute ideal float counts and keep fractional remainders
  float_counts: Dict[str, float] = {
      sym: length * (w / total_w) for sym, w in valid_items
  }
  # Use round() so weight shares translate cleanly into counts
  base_counts: Dict[str, int] = {sym: int(round(count)) for sym, count in float_counts.items()}
  remainders: List[Tuple[str, float]] = [
      (sym, float_counts[sym] - base_counts[sym]) for sym, _ in valid_items
  ]

  current_total = sum(base_counts.values())
  diff = length - current_total

  # Distribute remaining positions to symbols with largest remainders,
  # but NEVER touch heavy symbols.
  if diff != 0:
    non_heavy_remainders = [
        (sym, rem)
        for sym, rem in remainders
        if sym not in HEAVY_SYMBOLS
    ]
    if not non_heavy_remainders:
      raise ValueError(
          "Cannot adjust reel length without modifying heavy symbols; "
          "please adjust weights or include non-heavy symbols."
      )

    remainders_sorted = sorted(
        non_heavy_remainders, key=lambda x: x[1], reverse=(diff > 0)
    )
    idx = 0
    step = 1 if diff > 0 else -1
    while diff != 0 and remainders_sorted:
      sym, _ = remainders_sorted[idx % len(remainders_sorted)]
      new_val = base_counts[sym] + step
      if new_val >= 0:
        base_counts[sym] = new_val
        diff -= step
      idx += 1

  # At this point, base_counts must sum exactly to length
  if sum(base_counts.values()) != length:
    raise ValueError(
        "Internal error: counts do not sum to reel length after adjustment."
    )

  # Arrange symbols with heavy symbol spacing
  symbols = arrange_reel_with_spacing(base_counts, min_gap=9, rng=rng)
  counts = Counter(symbols)
  return ReelResult(symbols=symbols, counts=counts)


def print_summary(result: ReelResult) -> None:
  print("\nSymbol counts:")
  for sym, count in sorted(result.counts.items()):
    print(f"  {sym}: {count}")

  total = sum(result.counts.values())
  print("\nSymbol percentages:")
  for sym, count in sorted(result.counts.items()):
    pct = (count / total) * 100.0 if total > 0 else 0.0
    print(f"  {sym}: {pct:.2f}%")

  print(f"\nTotal length: {total}")

  print("\nReel (paste into your JSON `Symbols` array):")
  print("[")
  for i, sym in enumerate(result.symbols):
    sep = "," if i < len(result.symbols) - 1 else ""
    print(f'  "{sym}"{sep}')
  print("]")


def save_reel(result: ReelResult, path: Path) -> None:
  import json

  if not path.parent.exists():
    path.parent.mkdir(parents=True, exist_ok=True)
  with path.open("w", encoding="utf-8") as f:
    json.dump(result.symbols, f, indent=2)
    f.write("\n")
  print(f"\nReel saved to: {path}")


def main() -> None:
  rng = Random(SEED)

  if MODE not in {"percentages", "weights"}:
    raise ValueError('MODE must be "percentages" or "weights".')

  print(f"Mode: {MODE}")
  print(f"Reel length: {REEL_LENGTH}")

  if MODE == "percentages":
    result = generate_reel_from_percentages(REEL_LENGTH, SYMBOL_PERCENTAGES, rng)
  else:
    result = generate_reel_from_weights(REEL_LENGTH, SYMBOL_WEIGHTS, rng)

  print_summary(result)

  # Determine output file path
  if OUTPUT_FILE is not None:
    output_path = OUTPUT_FILE
  else:
    # Auto-generate path: scripts/Data/reel_<seed>_<length>.json
    seed_label = str(SEED) if SEED is not None else "random"
    data_dir = Path(__file__).parent / "Data"
    if not data_dir.exists():
      data_dir.mkdir(parents=True, exist_ok=True)
    output_path = data_dir / f"reel_{seed_label}_{REEL_LENGTH}.json"

  save_reel(result, output_path)


if __name__ == "__main__":
  main()


