#!/usr/bin/env python3
"""
Insert symbols into specific reels based on configurable percentage increases.

Intended to be paired with `replace_multiple_symbols.py` in removal mode:
- First, use `replace_multiple_symbols.py` to delete / reduce certain symbols.
- Then, run this script to INSERT new symbols (e.g., High2 / High3) so their counts
  increase by a given percentage on selected reels.

HOW TO RUN:
    python scripts/insert_symbols_by_reel.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - TARGET_REELSETS: Which reel sets to target
    - INSERT_RULES: List of insertion rules (see format below)
    - SEED: Random seed for reproducibility (None = random)

RULE FORMAT:
    Each rule is a dict with:
    - "symbol": str - symbol to insert (e.g., "High2", "High3")
    - "reels": list[str] - which reels to apply to (e.g., ["Reel1", "Reel2", "Reel3"])
    - "increase_percent": float - how much to increase the current count (e.g., 10.0)
      Example: current High2 count = 20, increase_percent = 10.0 -> add 2 more High2

NOTE:
    This script ONLY inserts symbols; it never deletes or replaces existing ones.
    Reel lengths will increase by the number of inserted symbols.
"""

from __future__ import annotations

import sys
from pathlib import Path
from random import Random
from typing import List, Set, Dict, Any

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import (  # type: ignore
    load_json_with_comments,
    save_json,
    find_reel_strips,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/103839.json")
OUTPUT_FILE = None  # Auto-generated as: 103839_inserted_symbols.json
TARGET_REELSETS = {"ReelSet9"}  # e.g., only operate on ReelSet3 after copying ReelSet1
SEED = None  # None = random, or integer for reproducibility

# Heavy symbols that must be spaced apart (minimum gap between them)
HEAVY_SYMBOLS = {"Wild", "Scatter", "SuperScatter", "LevelUpCoin"}
MIN_HEAVY_GAP = 8  # Minimum positions between heavy symbols

# Insertion rules
INSERT_RULES = [
    {
        "symbol": "Wild",
        "reels": ["Reel2", "Reel3", "Reel4", "Reel5"],
        "increase_percent": 40.0,
    },
    {
        "symbol": "LevelUpCoin",
        "reels": ["Reel1", "Reel2", "Reel3", "Reel4", "Reel5", "Reel6"],
        "increase_percent": 60.0,
    },
]

# ============================================================================
# END CONFIGURATION
# ============================================================================


def find_valid_insert_positions(
    symbols: List[str],
    symbol: str,
    count: int,
    min_gap: int,
    rng: Random,
) -> List[int]:
  """
  Find valid positions to insert symbols, ensuring heavy symbols maintain spacing.
  
  Returns list of positions where symbols can be inserted.
  """
  is_heavy = symbol in HEAVY_SYMBOLS
  
  if not is_heavy:
    # Non-heavy symbols can be inserted anywhere
    # Generate random positions
    positions = []
    for _ in range(count):
      pos = rng.randint(0, len(symbols))
      positions.append(pos)
    # Sort positions in reverse order for insertion (to avoid index shifting)
    return sorted(positions, reverse=True)
  
  # Heavy symbol: must maintain spacing
  # Find all existing heavy symbol positions
  existing_heavy_positions = [
      i for i, s in enumerate(symbols) if s in HEAVY_SYMBOLS
  ]
  
  # Find valid positions (at least min_gap away from any heavy symbol)
  valid_positions = []
  for pos in range(len(symbols) + 1):  # +1 because we can append at end
    # Check distance from all existing heavy symbols
    too_close = False
    for heavy_pos in existing_heavy_positions:
      distance = abs(pos - heavy_pos)
      if distance < min_gap:
        too_close = True
        break
    
    # Also check distance from already-planned insertions
    for planned_pos in valid_positions:
      distance = abs(pos - planned_pos)
      if distance < min_gap:
        too_close = True
        break
    
    if not too_close:
      valid_positions.append(pos)
  
  if len(valid_positions) < count:
    raise ValueError(
        f"Cannot insert {count} heavy symbol(s) '{symbol}' with gap {min_gap}. "
        f"Only {len(valid_positions)} valid positions available. "
        f"Reduce count or increase reel length."
    )
  
  # Randomly select positions
  chosen = rng.sample(valid_positions, count)
  # Sort in reverse for insertion order
  return sorted(chosen, reverse=True)


def apply_insert_rule(
    symbols: List[str],
    rule: Dict[str, Any],
    rng: Random,
) -> Dict[str, int]:
  """Apply a single insert rule to a symbol list."""
  sym = rule["symbol"]
  increase_percent = float(rule.get("increase_percent", 0.0))

  current_count = symbols.count(sym)

  if increase_percent <= 0.0:
    return {
        "symbol": sym,
        "original_count": current_count,
        "added_count": 0,
        "final_count": current_count,
    }

  # How many to add = round(current_count * (percent / 100))
  to_add = int(round(current_count * (increase_percent / 100.0)))

  if to_add <= 0:
    return {
        "symbol": sym,
        "original_count": current_count,
        "added_count": 0,
        "final_count": current_count,
    }

  # Find valid positions (respecting heavy symbol spacing if applicable)
  try:
    insert_positions = find_valid_insert_positions(
        symbols, sym, to_add, MIN_HEAVY_GAP, rng
    )
  except ValueError as e:
    print(f"  WARNING: {e}")
    return {
        "symbol": sym,
        "original_count": current_count,
        "added_count": 0,
        "final_count": current_count,
    }

  # Insert symbols at valid positions (reverse order to avoid index shifting)
  for pos in insert_positions:
    symbols.insert(pos, sym)

  final_count = symbols.count(sym)

  return {
      "symbol": sym,
      "original_count": current_count,
      "added_count": to_add,
      "final_count": final_count,
  }


def main() -> None:
  """Main execution function."""
  rng = Random(SEED)

  if not INPUT_FILE.exists():
    print(f"Error: Source file {INPUT_FILE} not found.")
    return

  # Determine output file
  if OUTPUT_FILE is None:
    output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_inserted_symbols.json"
  else:
    output_path = Path(OUTPUT_FILE)

  # Load data
  print(f"Loading {INPUT_FILE}...")
  data = load_json_with_comments(INPUT_FILE)

  target_reelsets: Set[str] | None = TARGET_REELSETS if TARGET_REELSETS else None

  # Process each reel strip in target reelsets
  all_summaries = []

  for symbol_set, reel_set, reel_name in find_reel_strips(data, target_reelsets, None):
    symbols: List[str] = symbol_set.get("Symbols", [])
    original_length = len(symbols)

    # Find applicable rules for this reel
    applicable_rules = [
        rule for rule in INSERT_RULES if reel_name in rule.get("reels", [])
    ]

    if not applicable_rules:
      continue

    # Store original counts for each rule symbol
    original_counts: Dict[str, int] = {}
    for rule in applicable_rules:
      s = rule["symbol"]
      original_counts[s] = symbols.count(s)

    # Apply all applicable insert rules
    rule_results = []
    for rule in applicable_rules:
      result = apply_insert_rule(symbols, rule, rng)
      rule_results.append(result)

    final_length = len(symbols)
    length_change = final_length - original_length

    all_summaries.append({
        "name": f"{reel_set}{reel_name}",
        "original_length": original_length,
        "final_length": final_length,
        "length_change": length_change,
        "original_counts": original_counts.copy(),
        "rule_results": rule_results,
    })

  if not all_summaries:
    print("No matching reel strips found or no insert rules applicable.")
    return

  # Save output
  print(f"Saving to {output_path}...")
  save_json(data, output_path)

  # Print summary
  print(f"\n{'='*60}")
  print(f"Symbol Insertion Summary")
  print(f"{'='*60}")
  print(f"Reels Processed: {len(all_summaries)}")
  print(f"\nPer-Reel Details:")
  for summary in all_summaries:
    print(f"\n  {summary['name']}:")
    print(f"    Length: {summary['original_length']} -> {summary['final_length']} "
          f"({summary['length_change']:+d})")
    print(f"    Original counts:")
    for sym, count in summary['original_counts'].items():
      print(f"      {sym}: {count}")
    print(f"    Insertions:")
    for result in summary['rule_results']:
      print(f"      {result['symbol']}: {result['original_count']} -> "
            f"{result['final_count']} (added {result['added_count']})")

  print(f"\nOutput saved to: {output_path}")
  print(f"{'='*60}")


if __name__ == "__main__":
  main()


