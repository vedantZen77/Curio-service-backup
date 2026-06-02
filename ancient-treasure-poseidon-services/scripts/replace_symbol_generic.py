#!/usr/bin/env python3
"""
Generic symbol replacement script - replace one symbol with another at a percentage.

HOW TO RUN:
    python scripts/replace_symbol_generic.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - SOURCE_SYMBOL: Symbol to replace (e.g., "Wild")
    - REPLACEMENT_SYMBOL: Symbol to replace with (e.g., "Low3")
    - REPLACEMENT_PERCENT: Percentage of source symbols to replace (0-100)
    - TARGET_REELSETS: Which reel sets to target (None = all matching)
    - TARGET_REELS: Which reels to target (None = all matching)
    - SEED: Random seed for reproducibility (None = random)
"""

from __future__ import annotations

import sys
from pathlib import Path
from random import Random
from typing import List, Set

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import (
    load_json_with_comments,
    save_json,
    find_reel_strips,
    calc_replacement_count,
    scatter_replace,
    get_symbol_indices,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/103839.json")
OUTPUT_FILE = None  # Auto-generated as: 103839_symbol_replaced.json
SOURCE_SYMBOL = "Wild"  # Symbol to find and replace
REPLACEMENT_SYMBOL = "Low3"  # Symbol to replace with
REPLACEMENT_PERCENT = 33.0  # Percentage of source symbols to replace (0-100)
TARGET_REELSETS = {"ReelSet1", "ReelSet2", "ReelSet3", "ReelSet4", "ReelSet9"}  # None = all
TARGET_REELS = {"Reel2", "Reel3", "Reel4", "Reel5"}  # None = all
SEED = None  # None = random, or integer for reproducibility

# ============================================================================
# END CONFIGURATION
# ============================================================================


def main() -> None:
    """Main execution function."""
    # Setup
    rng = Random(SEED)
    
    if not INPUT_FILE.exists():
        print(f"Error: Source file {INPUT_FILE} not found.")
        return
    
    # Determine output file
    if OUTPUT_FILE is None:
        safe_source = SOURCE_SYMBOL.lower().replace(" ", "_")
        safe_replacement = REPLACEMENT_SYMBOL.lower().replace(" ", "_")
        output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_{safe_source}_to_{safe_replacement}.json"
    else:
        output_path = Path(OUTPUT_FILE)
    
    # Load data
    print(f"Loading {INPUT_FILE}...")
    data = load_json_with_comments(INPUT_FILE)
    
    # Find target reel strips
    target_reelsets: Set[str] | None = TARGET_REELSETS if TARGET_REELSETS else None
    target_reels: Set[str] | None = TARGET_REELS if TARGET_REELS else None
    
    reel_strips = find_reel_strips(data, target_reelsets, target_reels)
    
    if not reel_strips:
        print("No matching reel strips found.")
        return
    
    # Process each reel strip
    summaries = []
    total_replaced = 0
    total_original = 0
    
    for symbol_set, reel_set, reel_name in reel_strips:
        symbols: List[str] = symbol_set.get("Symbols", [])
        original_count = symbols.count(SOURCE_SYMBOL)
        total_original += original_count
        
        if original_count == 0:
            summaries.append({
                "name": f"{reel_set}{reel_name}",
                "original": 0,
                "replaced": 0,
                "remaining": 0
            })
            continue
        
        # Calculate replacement count
        replacement_count = calc_replacement_count(original_count, REPLACEMENT_PERCENT / 100.0)
        
        # Find indices
        indices = get_symbol_indices(symbols, {SOURCE_SYMBOL})
        
        # Perform replacement
        actual_replaced = scatter_replace(symbols, indices, replacement_count, 
                                         REPLACEMENT_SYMBOL, rng)
        total_replaced += actual_replaced
        
        summaries.append({
            "name": f"{reel_set}{reel_name}",
            "original": original_count,
            "replaced": actual_replaced,
            "remaining": original_count - actual_replaced
        })
    
    # Save output
    print(f"Saving to {output_path}...")
    save_json(data, output_path)
    
    # Print summary
    print(f"\n{'='*60}")
    print(f"Symbol Replacement Summary")
    print(f"{'='*60}")
    print(f"Source Symbol: {SOURCE_SYMBOL}")
    print(f"Replacement Symbol: {REPLACEMENT_SYMBOL}")
    print(f"Replacement Percentage: {REPLACEMENT_PERCENT}%")
    print(f"Reels Processed: {len(reel_strips)}")
    print(f"Total Original: {total_original}")
    print(f"Total Replaced: {total_replaced}")
    print(f"\nPer-Reel Details:")
    for summary in summaries:
        if summary["original"] > 0:
            print(f"  {summary['name']}: {summary['original']} -> "
                  f"{summary['replaced']} replaced, {summary['remaining']} remaining")
    print(f"\nOutput saved to: {output_path}")
    print(f"{'='*60}")


if __name__ == "__main__":
    main()

