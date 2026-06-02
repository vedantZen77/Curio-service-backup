#!/usr/bin/env python3
"""
Adjust payouts of all \"AB\" symbols in the PayTables by dividing them by a factor.

Example:
    If High1 has payout 25, and High1AB has payout 10, dividing High1AB by 2 -> 5.

HOW TO RUN:
    python scripts/adjust_ab_payouts.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - PAYTABLE_NAMES: Which paytables to adjust (None = all)
    - SUFFIX: Symbol name suffix to match (default: \"AB\")
    - DIVIDE_FACTOR: Factor by which to divide payouts (default: 2.0)
"""

from __future__ import annotations

import sys
from pathlib import Path
from typing import List, Dict, Any

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import (  # type: ignore
    load_json_with_comments,
    save_json,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/103839.json")
OUTPUT_FILE = None  # Auto-generated as: 103839_ab_payouts_adjusted.json

# Names of paytables to adjust; set to None to adjust all
PAYTABLE_NAMES: List[str] | None = ["BaseTable"]

# Suffix of symbols to adjust (e.g., \"AB\" -> High1AB, Low1AB, etc.)
SUFFIX = "AB"

# Divide payouts by this factor
DIVIDE_FACTOR = 2.0

# Minimum absolute payout to touch; set to 0 to include all
MIN_PAYOUT = 0.0


# ============================================================================
# END CONFIGURATION
# ============================================================================


def adjust_ab_payouts() -> None:
  if not INPUT_FILE.exists():
    print(f"Error: Source file {INPUT_FILE} not found.")
    return

  print(f"Loading {INPUT_FILE}...")
  data = load_json_with_comments(INPUT_FILE)

  paytables: List[Dict[str, Any]] = data.get("PayTables", [])
  if not paytables:
    print("No PayTables found in JSON.")
    return

  total_entries_touched = 0

  for pt in paytables:
    name = pt.get("Name", "")
    if PAYTABLE_NAMES is not None and name not in PAYTABLE_NAMES:
      continue

    groups = pt.get("Groups", [])
    for group in groups:
      entries = group.get("Entries", [])
      for entry in entries:
        symbol = entry.get("Symbol")
        if not isinstance(symbol, str):
          continue
        if not symbol.endswith(SUFFIX):
          continue

        payout = entry.get("Payout")
        if not isinstance(payout, (int, float)):
          continue
        if abs(payout) < MIN_PAYOUT:
          continue

        new_payout = payout / DIVIDE_FACTOR
        entry["Payout"] = new_payout
        total_entries_touched += 1

  if total_entries_touched == 0:
    print("No matching AB entries found to adjust.")
  else:
    print(f"Adjusted payouts for {total_entries_touched} entries "
          f"(symbols ending with '{SUFFIX}') by dividing by {DIVIDE_FACTOR}.")

  # Determine output file path
  if OUTPUT_FILE is None:
    output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_ab_payouts_adjusted.json"
  else:
    output_path = Path(OUTPUT_FILE)

  print(f"Saving to {output_path}...")
  save_json(data, output_path)
  print("Done.")


if __name__ == "__main__":
  adjust_ab_payouts()


