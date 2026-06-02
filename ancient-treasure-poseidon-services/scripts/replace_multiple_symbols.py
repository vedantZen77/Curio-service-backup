#!/usr/bin/env python3
"""
Replace or remove multiple symbols at once with different ratios (atomic operation).

HOW TO RUN:
    python scripts/replace_multiple_symbols.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - REPLACEMENTS: List of replacement rules (see format below)
    - TARGET_REELSETS: Which reel sets to target (None = all matching)
    - TARGET_REELS: Which reels to target (None = all matching)
    - SEED: Random seed for reproducibility (None = random)

REPLACEMENT FORMAT:
    Each replacement is a dict with:
    - "source": str or list[str] - symbol(s) to find
    - "replacement": str or list[str] or None or [] - symbol(s) to replace with
      * If None or empty list/string: REMOVE mode (symbols deleted, reel length reduced)
    - "percent": float - percentage to replace/remove (0-100)
    - "split_ratio": list[float] (optional) - if replacement is list, how to split
      Example: [0.5, 0.5] means 50% to first replacement, 50% to second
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
    scatter_replace,
    get_symbol_indices,
)

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/103839.json")
OUTPUT_FILE = None  # Auto-generated as: 103839_multiple_replacements.json
TARGET_REELSETS = {"ReelSet1"}
TARGET_REELS = {"Reel1", "Reel2", "Reel3", "Reel4", "Reel5", "Reel6"}
SEED = None  # None = random, or integer for reproducibility

# Replacement rules
REPLACEMENTS = [
    {
        "source": ["Low2", "Low3"],
        "replacement": None,
        "percent": 25.0,
        # "split_ratio": [0.25, 0.25, 0.25, 0.25]
    },
    # Example: Remove symbols (reel length will decrease)
    # {
    #     "source": "High1",
    #     "replacement": None,  # None = removal mode
    #     "percent": 50.0,
    # },
    # {
    #     "source": ["High2", "High3"],
    #     "replacement": [],  # Empty list = removal mode
    #     "percent": 100.0,
    # },
]

# ============================================================================
# END CONFIGURATION
# ============================================================================


def apply_replacement(symbols: List[str], replacement_rule: Dict[str, Any], 
                     rng: Random) -> Dict[str, int]:
    """Apply a single replacement rule to a symbol list."""
    stats: Dict[str, int] = {}
    
    # Normalize source to set
    source = replacement_rule["source"]
    source_set = {source} if isinstance(source, str) else set(source)
    
    # Check if this is removal mode
    replacement = replacement_rule.get("replacement", None)
    is_removal = (
        replacement is None or
        replacement == "" or
        (isinstance(replacement, list) and len(replacement) == 0)
    )
    
    # Find all matching indices
    matching_indices = get_symbol_indices(symbols, source_set)
    
    if not matching_indices:
        return stats
    
    # Calculate replacement/removal count
    percent = replacement_rule["percent"] / 100.0
    replacement_count = calc_replacement_count(len(matching_indices), percent)
    
    if replacement_count == 0:
        return stats
    
    # Select indices to replace/remove
    chosen_indices = rng.sample(matching_indices, replacement_count)
    
    if is_removal:
        # Removal mode: delete symbols (must sort in reverse to avoid index shifting)
        chosen_indices_sorted = sorted(chosen_indices, reverse=True)
        for idx in chosen_indices_sorted:
            symbols.pop(idx)
        source_str = source if isinstance(source, str) else '+'.join(source)
        stats[f"{source_str}->REMOVED"] = replacement_count
    else:
        # Replacement mode
        is_single_replacement = isinstance(replacement, str)
        
        if not is_single_replacement:
            split_ratio = replacement_rule.get("split_ratio", None)
            if split_ratio is None:
                # Equal split
                split_ratio = [1.0 / len(replacement)] * len(replacement)
            # Normalize split_ratio to sum to 1.0
            total = sum(split_ratio)
            split_ratio = [r / total for r in split_ratio]
        
        if is_single_replacement:
            # Simple replacement
            for idx in chosen_indices:
                symbols[idx] = replacement
            source_str = source if isinstance(source, str) else '+'.join(source)
            stats[f"{source_str}->{replacement}"] = replacement_count
        else:
            # Split replacement
            rng.shuffle(chosen_indices)
            replacement_list = replacement if isinstance(replacement, list) else [replacement]
            
            # Calculate counts for each replacement symbol
            counts = []
            remaining = replacement_count
            for i, ratio in enumerate(split_ratio[:-1]):
                count = int(round(replacement_count * ratio))
                counts.append(count)
                remaining -= count
            counts.append(remaining)  # Last one gets remainder
            
            # Apply replacements
            idx_offset = 0
            for i, (repl_symbol, count) in enumerate(zip(replacement_list, counts)):
                for j in range(count):
                    if idx_offset + j < len(chosen_indices):
                        symbols[chosen_indices[idx_offset + j]] = repl_symbol
                idx_offset += count
                
                source_str = source if isinstance(source, str) else '+'.join(source)
                stats[f"{source_str}->{repl_symbol}"] = count
    
    return stats


def main() -> None:
    """Main execution function."""
    # Setup
    rng = Random(SEED)
    
    if not INPUT_FILE.exists():
        print(f"Error: Source file {INPUT_FILE} not found.")
        return
    
    # Determine output file
    if OUTPUT_FILE is None:
        output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_multiple_replacements.json"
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
        
        # Store original counts for each source symbol
        original_counts: Dict[str, int] = {}
        for rule in REPLACEMENTS:
            source = rule["source"]
            source_set = {source} if isinstance(source, str) else set(source)
            for sym in source_set:
                original_counts[sym] = symbols.count(sym)
        
        # Apply all replacements (atomic - all calculated before applying)
        reel_stats: Dict[str, int] = {}
        for rule in REPLACEMENTS:
            rule_stats = apply_replacement(symbols, rule, rng)
            reel_stats.update(rule_stats)
        
        final_length = len(symbols)
        length_change = final_length - original_length
        
        all_summaries.append({
            "name": f"{reel_set}{reel_name}",
            "original_length": original_length,
            "final_length": final_length,
            "length_change": length_change,
            "original_counts": original_counts.copy(),
            "replacements": reel_stats
        })
    
    # Save output
    print(f"Saving to {output_path}...")
    save_json(data, output_path)
    
    # Print summary
    print(f"\n{'='*60}")
    print(f"Multiple Symbol Replacement Summary")
    print(f"{'='*60}")
    print(f"Reels Processed: {len(reel_strips)}")
    print(f"\nPer-Reel Details:")
    for summary in all_summaries:
        print(f"\n  {summary['name']}:")
        print(f"    Length: {summary['original_length']} -> {summary['final_length']} "
              f"({summary['length_change']:+d})")
        print(f"    Original counts:")
        for sym, count in summary['original_counts'].items():
            print(f"      {sym}: {count}")
        print(f"    Replacements/Removals:")
        for key, count in summary['replacements'].items():
            print(f"      {key}: {count}")
    print(f"\nOutput saved to: {output_path}")
    print(f"{'='*60}")


if __name__ == "__main__":
    main()

