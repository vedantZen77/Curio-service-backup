#!/usr/bin/env python3
"""
Adjust symbol counts based on reel position with configurable rules.

HOW TO RUN:
    python scripts/adjust_symbol_counts_by_reel.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - TARGET_REELSETS: Which reel sets to target
    - RULES: List of adjustment rules (see format below)
    - REPLACEMENT_SYMBOL: Symbol to replace deleted symbols with
    - SEED: Random seed for reproducibility (None = random)

RULE FORMAT:
    Each rule is a dict with:
    - "symbol": str - symbol to adjust (e.g., "Low1", "Low4", "Low5")
    - "reels": list[str] - which reels to apply to (e.g., ["Reel1", "Reel2", "Reel3"])
    - "action": str - "halve_if_above" or "reduce_by_percent"
    - "threshold": int (optional) - for "halve_if_above", minimum count to trigger
    - "percent": float (optional) - for "reduce_by_percent", percentage to reduce (0-100)
    - "min_percent": float (optional) - for "reduce_by_percent", minimum percentage
    - "max_percent": float (optional) - for "reduce_by_percent", maximum percentage
      (if min/max specified, uses random value in range)
"""

from __future__ import annotations

import sys
from pathlib import Path
from random import Random
from typing import List, Set, Dict, Any

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import (
    load_json_with_comments,
    save_json,
    find_reel_strips,
    calc_replacement_count,
    get_symbol_indices,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/104998.json")
OUTPUT_FILE = None  # Auto-generated as: 104998_symbol_adjusted.json
TARGET_REELSETS = {"ReelSet1"}
REPLACEMENT_SYMBOL = "Low6"  # Symbol to replace deleted symbols with
SEED = None  # None = random, or integer for reproducibility

# Adjustment rules
RULES = [
    {
        "symbol": "Low5",
        "reels": ["Reel1", "Reel2", "Reel3"],
        "action": "halve_if_above",
        "threshold": 10,
    },
    {
        "symbol": "Low5",
        "reels": ["Reel4", "Reel5", "Reel6"],
        "action": "reduce_by_percent",
        "percent": 25.0,
    },
    {
        "symbol": "Low4",
        "reels": ["Reel1", "Reel2", "Reel3", "Reel4", "Reel5", "Reel6"],
        "action": "reduce_by_percent",
        "min_percent": 15.0,
        "max_percent": 20.0,
    },
    {
        "symbol": "Low1",
        "reels": ["Reel1", "Reel2", "Reel3", "Reel4", "Reel5", "Reel6"],
        "action": "reduce_by_percent",
        "percent": 40.0,
    },
]

# ============================================================================
# END CONFIGURATION
# ============================================================================


def apply_rule(
    symbols: List[str],
    rule: Dict[str, Any],
    replacement_symbol: str,
    rng: Random,
) -> Dict[str, Any]:
    """Apply a single rule to a symbol list."""
    symbol = rule["symbol"]
    action = rule["action"]
    
    # Find all matching indices
    matching_indices = get_symbol_indices(symbols, {symbol})
    current_count = len(matching_indices)
    
    if current_count == 0:
        return {
            "symbol": symbol,
            "original_count": 0,
            "removed_count": 0,
            "final_count": 0,
        }
    
    # Calculate how many to remove
    if action == "halve_if_above":
        threshold = rule.get("threshold", 0)
        if current_count > threshold:
            remove_count = current_count // 2  # Halve
        else:
            remove_count = 0
    elif action == "reduce_by_percent":
        if "min_percent" in rule and "max_percent" in rule:
            # Random percentage in range
            min_pct = rule["min_percent"]
            max_pct = rule["max_percent"]
            percent = rng.uniform(min_pct, max_pct)
        else:
            percent = rule.get("percent", 0.0)
        remove_count = calc_replacement_count(current_count, percent / 100.0)
    else:
        raise ValueError(f"Unknown action: {action}")
    
    if remove_count == 0:
        return {
            "symbol": symbol,
            "original_count": current_count,
            "removed_count": 0,
            "final_count": current_count,
        }
    
    # Select indices to replace (randomly scattered)
    chosen_indices = rng.sample(matching_indices, remove_count)
    
    # Replace symbols with replacement_symbol (maintains length)
    for idx in chosen_indices:
        symbols[idx] = replacement_symbol
    
    return {
        "symbol": symbol,
        "original_count": current_count,
        "removed_count": remove_count,
        "final_count": current_count - remove_count,
    }


def main() -> None:
    """Main execution function."""
    # Setup
    rng = Random(SEED)
    
    if not INPUT_FILE.exists():
        print(f"Error: Source file {INPUT_FILE} not found.")
        return
    
    # Determine output file
    if OUTPUT_FILE is None:
        output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_symbol_adjusted.json"
    else:
        output_path = Path(OUTPUT_FILE)
    
    # Load data
    print(f"Loading {INPUT_FILE}...")
    data = load_json_with_comments(INPUT_FILE)
    
    # Find target reel strips
    target_reelsets: Set[str] | None = TARGET_REELSETS if TARGET_REELSETS else None
    
    # Process each reel strip
    all_summaries = []
    
    for symbol_set, reel_set, reel_name in find_reel_strips(data, target_reelsets, None):
        symbols: List[str] = symbol_set.get("Symbols", [])
        original_length = len(symbols)
        
        # Find applicable rules for this reel
        applicable_rules = [
            rule for rule in RULES if reel_name in rule.get("reels", [])
        ]
        
        if not applicable_rules:
            continue
        
        # Store original counts
        original_counts: Dict[str, int] = {}
        for rule in applicable_rules:
            sym = rule["symbol"]
            original_counts[sym] = symbols.count(sym)
        
        # Apply all applicable rules
        rule_results = []
        for rule in applicable_rules:
            result = apply_rule(symbols, rule, REPLACEMENT_SYMBOL, rng)
            rule_results.append(result)
        
        final_length = len(symbols)
        # Length should remain the same (we're replacing, not removing)
        if final_length != original_length:
            print(f"WARNING: Length changed for {reel_set}{reel_name}!")
        
        all_summaries.append({
            "name": f"{reel_set}{reel_name}",
            "original_length": original_length,
            "final_length": final_length,
            "original_counts": original_counts.copy(),
            "rule_results": rule_results,
        })
    
    if not all_summaries:
        print("No matching reel strips found or no rules applicable.")
        return
    
    # Save output
    print(f"Saving to {output_path}...")
    save_json(data, output_path)
    
    # Print summary
    print(f"\n{'='*60}")
    print(f"Symbol Count Adjustment Summary")
    print(f"{'='*60}")
    print(f"Replacement Symbol: {REPLACEMENT_SYMBOL}")
    print(f"Reels Processed: {len(all_summaries)}")
    print(f"\nPer-Reel Details:")
    for summary in all_summaries:
        print(f"\n  {summary['name']}:")
        print(f"    Length: {summary['original_length']} (unchanged)")
        print(f"    Original counts:")
        for sym, count in summary['original_counts'].items():
            print(f"      {sym}: {count}")
        print(f"    Adjustments:")
        for result in summary['rule_results']:
            print(f"      {result['symbol']}: {result['original_count']} -> "
                  f"{result['final_count']} (replaced {result['removed_count']} with {REPLACEMENT_SYMBOL})")
    print(f"\nOutput saved to: {output_path}")
    print(f"{'='*60}")


if __name__ == "__main__":
    main()

