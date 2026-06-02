#!/usr/bin/env python3
"""
Adjust MegawaysConfig weights for the last 3 density lengths (6, 7, 8).

HOW TO RUN:
    python scripts/adjust_megaways_weights.py

CONFIGURATION:
    Edit the CONFIG section below to adjust:
    - INPUT_FILE: Source JSON file path
    - OUTPUT_FILE: Output file path (auto-generated if None)
    - PERCENT_CHANGE: Percentage to adjust (positive = increase Strong, negative = decrease Weak)
    - TARGET_DISPLAYS: Which displays to adjust (None = all)
    - SEED: Random seed for reproducibility (None = random)
"""

from __future__ import annotations

import sys
from pathlib import Path
from random import Random
from typing import List

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

from rtp_utils import load_json_with_comments, save_json

# ============================================================================
# CONFIGURATION - Edit these values
# ============================================================================

INPUT_FILE = Path("src/Game/Data/103839.json")
OUTPUT_FILE = None  # Auto-generated as: 103839_megaways_adjusted.json
PERCENT_CHANGE = 2.0  # Positive = increase Strong weights, Negative = decrease Weak weights
TARGET_DISPLAYS = None  # None = all displays, or ["ReelSet1", "ReelSet2"] for specific
SEED = None  # None = random, or integer for reproducibility

# ============================================================================
# END CONFIGURATION
# ============================================================================


def adjust_density_weights(weights: List[int], percent_change: float, 
                          is_increase: bool) -> List[int]:
    """Adjust last 3 weights by percentage."""
    if len(weights) < 3:
        return weights
    
    # Get last 3 weights
    last_3 = weights[-3:]
    remaining = weights[:-3]
    
    # Calculate adjustment
    multiplier = 1.0 + (abs(percent_change) / 100.0)
    if not is_increase:
        multiplier = 1.0 / multiplier
    
    # Adjust last 3 weights, preserving relative ratios
    total_last_3 = sum(last_3)
    if total_last_3 == 0:
        return weights
    
    adjusted = []
    for w in last_3:
        ratio = w / total_last_3 if total_last_3 > 0 else 1.0 / len(last_3)
        new_total = total_last_3 * multiplier
        adjusted.append(int(round(ratio * new_total)))
    
    # Ensure minimum value of 1 for each weight
    adjusted = [max(1, w) for w in adjusted]
    
    return remaining + adjusted


def main() -> None:
    """Main execution function."""
    # Setup
    rng = Random(SEED)
    
    if not INPUT_FILE.exists():
        print(f"Error: Source file {INPUT_FILE} not found.")
        return
    
    # Determine output file
    if OUTPUT_FILE is None:
        output_path = INPUT_FILE.parent / f"{INPUT_FILE.stem}_megaways_adjusted.json"
    else:
        output_path = Path(OUTPUT_FILE)
    
    # Load data
    print(f"Loading {INPUT_FILE}...")
    data = load_json_with_comments(INPUT_FILE)
    
    # Find MegaWaysConfig
    logic = data.get("Logic", {})
    megaways_config = logic.get("MegaWaysConfig", [])
    
    if not megaways_config:
        print("Error: MegaWaysConfig not found in JSON.")
        return
    
    # Determine if increasing or decreasing
    is_increase = PERCENT_CHANGE > 0
    
    # Process each display config
    summaries = []
    for display_config in megaways_config:
        display_name = display_config.get("Display", "Unknown")
        
        # Filter by target displays
        if TARGET_DISPLAYS and display_name not in TARGET_DISPLAYS:
            continue
        
        density_configs = display_config.get("DisplayDensityConfig", [])
        display_summary = {
            "display": display_name,
            "adjusted_types": []
        }
        
        for density_config in density_configs:
            config_type = density_config.get("Type", "")
            
            # Only adjust Strong for increases, Weak for decreases
            if is_increase and config_type != "Strong":
                continue
            if not is_increase and config_type != "Weak":
                continue
            
            density_weights = density_config.get("DensityWeights", [])
            if not density_weights:
                continue
            
            # Adjust each column's weights
            adjusted_count = 0
            for col_weights in density_weights:
                original = col_weights.copy()
                adjusted = adjust_density_weights(col_weights, PERCENT_CHANGE, is_increase)
                col_weights[:] = adjusted
                if original != adjusted:
                    adjusted_count += 1
            
            if adjusted_count > 0:
                display_summary["adjusted_types"].append({
                    "type": config_type,
                    "columns": adjusted_count
                })
        
        if display_summary["adjusted_types"]:
            summaries.append(display_summary)
    
    # Save output
    print(f"Saving to {output_path}...")
    save_json(data, output_path)
    
    # Print summary
    print(f"\n{'='*60}")
    print(f"Megaways Weight Adjustment Summary")
    print(f"{'='*60}")
    print(f"Percent Change: {PERCENT_CHANGE:+.1f}%")
    print(f"Direction: {'Increase Strong' if is_increase else 'Decrease Weak'}")
    print(f"Displays Adjusted: {len(summaries)}")
    print(f"\nDetails:")
    for summary in summaries:
        print(f"  {summary['display']}:")
        for adj in summary['adjusted_types']:
            print(f"    - {adj['type']}: {adj['columns']} columns adjusted")
    print(f"\nOutput saved to: {output_path}")
    print(f"{'='*60}")


if __name__ == "__main__":
    main()

