#!/usr/bin/env python3
"""
Adjust reel strips to match target symbol percentages.

HOW TO RUN:
    python scripts/adjust_to_target_percentages.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - TARGET_PERCENTAGES: Dict of symbol -> target percentage (0-100)
    - TOLERANCES: Dict of symbol -> tolerance (default ±1.0%)
    - TARGET_REELSETS: Which reel sets to target (None = all matching)
    - TARGET_REELS: Which reels to target (None = all matching)
    - MAX_ITERATIONS: Maximum adjustment iterations (default 10)
    - SEED: Random seed for reproducibility (None = random)
"""

from __future__ import annotations

import sys
from pathlib import Path
from random import Random
from typing import List, Set, Dict

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import (
    load_json_with_comments,
    save_json,
    find_reel_strips,
    calculate_symbol_percentages,
    get_symbol_indices,
    scatter_replace,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/104998.json")
OUTPUT_FILE = None  # Auto-generated as: 104998_target_percentages.json
TARGET_REELSETS = {"ReelSet1", "ReelSet2", "ReelSet3", "ReelSet4", "ReelSet9"}
TARGET_REELS = {"Reel2", "Reel3", "Reel4", "Reel5"}
SEED = None  # None = random, or integer for reproducibility
MAX_ITERATIONS = 10  # Maximum adjustment iterations per reel

# Target percentages for each symbol (0-100)
TARGET_PERCENTAGES = {
    "Scatter": 2.0,
    "Wild": 1.5,
    # Add more symbols as needed
}

# Tolerance for each symbol (default ±1.0% if not specified)
TOLERANCES = {
    "Scatter": 0.5,
    "Wild": 0.3,
    # Add more symbols as needed, or leave empty to use default
}

DEFAULT_TOLERANCE = 1.0  # Default tolerance if not specified

# ============================================================================
# END CONFIGURATION
# ============================================================================


def get_tolerance(symbol: str) -> float:
    """Get tolerance for a symbol."""
    return TOLERANCES.get(symbol, DEFAULT_TOLERANCE)


def is_within_tolerance(actual: float, target: float, symbol: str) -> bool:
    """Check if actual percentage is within tolerance of target."""
    tolerance = get_tolerance(symbol)
    return abs(actual - target) <= tolerance


def find_replacement_candidates(symbols: List[str], exclude_symbols: Set[str]) -> List[int]:
    """Find indices of symbols that can be replaced (not in exclude set)."""
    return [idx for idx, sym in enumerate(symbols) if sym not in exclude_symbols]


def adjust_reel_to_targets(symbols: List[str], targets: Dict[str, float], 
                           rng: Random) -> Dict[str, Dict[str, float]]:
    """Adjust a single reel to match target percentages."""
    stats: Dict[str, Dict[str, float]] = {}
    total_length = len(symbols)
    
    if total_length == 0:
        return stats
    
    # Track symbols we're adjusting
    target_symbols = set(targets.keys())
    
    # Iterative adjustment
    for iteration in range(MAX_ITERATIONS):
        current_percentages = calculate_symbol_percentages(symbols, target_symbols)
        all_within_tolerance = True
        
        for symbol, target_pct in targets.items():
            current_pct = current_percentages.get(symbol, 0.0)
            
            if is_within_tolerance(current_pct, target_pct, symbol):
                continue
            
            all_within_tolerance = False
            
            # Calculate how many symbols we need
            target_count = int(round((target_pct / 100.0) * total_length))
            current_count = symbols.count(symbol)
            needed_change = target_count - current_count
            
            if needed_change == 0:
                continue
            
            if needed_change > 0:
                # Need to add symbols - replace non-target symbols
                exclude = target_symbols.copy()
                candidates = find_replacement_candidates(symbols, exclude)
                
                if len(candidates) >= needed_change:
                    chosen = rng.sample(candidates, needed_change)
                    for idx in chosen:
                        symbols[idx] = symbol
            else:
                # Need to remove symbols - replace with most common non-target symbol
                indices = get_symbol_indices(symbols, {symbol})
                to_remove = min(len(indices), abs(needed_change))
                
                if to_remove > 0:
                    # Find most common symbol that's not a target
                    non_target_counts: Dict[str, int] = {}
                    for sym in symbols:
                        if sym not in target_symbols:
                            non_target_counts[sym] = non_target_counts.get(sym, 0) + 1
                    
                    if non_target_counts:
                        replacement = max(non_target_counts.items(), key=lambda x: x[1])[0]
                        chosen = rng.sample(indices, to_remove)
                        for idx in chosen:
                            symbols[idx] = replacement
        
        if all_within_tolerance:
            break
    
    # Final statistics
    final_percentages = calculate_symbol_percentages(symbols, target_symbols)
    for symbol in targets:
        stats[symbol] = {
            "target": targets[symbol],
            "final": final_percentages.get(symbol, 0.0),
            "difference": final_percentages.get(symbol, 0.0) - targets[symbol],
            "within_tolerance": is_within_tolerance(
                final_percentages.get(symbol, 0.0), targets[symbol], symbol
            )
        }
    
    return stats


def main() -> None:
    """Main execution function."""
    # Setup
    rng = Random(SEED)
    
    if not INPUT_FILE.exists():
        print(f"Error: Source file {INPUT_FILE} not found.")
        return
    
    if not TARGET_PERCENTAGES:
        print("Error: TARGET_PERCENTAGES is empty. Please configure target percentages.")
        return
    
    # Determine output file
    if OUTPUT_FILE is None:
        output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_target_percentages.json"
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
    all_summaries = []
    
    for symbol_set, reel_set, reel_name in reel_strips:
        symbols: List[str] = symbol_set.get("Symbols", [])
        original_length = len(symbols)
        
        # Store original percentages
        original_percentages = calculate_symbol_percentages(symbols, set(TARGET_PERCENTAGES.keys()))
        
        # Adjust to targets
        stats = adjust_reel_to_targets(symbols, TARGET_PERCENTAGES, rng)
        
        # Verify length unchanged
        if len(symbols) != original_length:
            print(f"WARNING: Length changed for {reel_set}{reel_name}!")
        
        all_summaries.append({
            "name": f"{reel_set}{reel_name}",
            "original": original_percentages,
            "stats": stats
        })
    
    # Save output
    print(f"Saving to {output_path}...")
    save_json(data, output_path)
    
    # Print summary
    print(f"\n{'='*60}")
    print(f"Target Percentage Adjustment Summary")
    print(f"{'='*60}")
    print(f"Reels Processed: {len(reel_strips)}")
    print(f"\nTarget Percentages:")
    for symbol, target in TARGET_PERCENTAGES.items():
        tolerance = get_tolerance(symbol)
        print(f"  {symbol}: {target}% (±{tolerance}%)")
    
    print(f"\nPer-Reel Details:")
    for summary in all_summaries:
        print(f"\n  {summary['name']}:")
        for symbol in TARGET_PERCENTAGES.keys():
            orig = summary['original'].get(symbol, 0.0)
            stats = summary['stats'].get(symbol, {})
            final = stats.get('final', 0.0)
            diff = stats.get('difference', 0.0)
            within = stats.get('within_tolerance', False)
            status = "✓" if within else "✗"
            print(f"    {symbol}: {orig:.2f}% -> {final:.2f}% "
                  f"(target: {TARGET_PERCENTAGES[symbol]}%, diff: {diff:+.2f}%) {status}")
    
    # Overall summary
    print(f"\nOverall Results:")
    all_within = True
    for symbol in TARGET_PERCENTAGES.keys():
        within_count = sum(1 for s in all_summaries 
                          if s['stats'].get(symbol, {}).get('within_tolerance', False))
        total = len(all_summaries)
        print(f"  {symbol}: {within_count}/{total} reels within tolerance")
        if within_count < total:
            all_within = False
    
    print(f"\nOutput saved to: {output_path}")
    if not all_within:
        print(f"WARNING: Some reels did not reach target percentages within tolerance.")
        print(f"Consider increasing MAX_ITERATIONS or adjusting TOLERANCES.")
    print(f"{'='*60}")


if __name__ == "__main__":
    main()

