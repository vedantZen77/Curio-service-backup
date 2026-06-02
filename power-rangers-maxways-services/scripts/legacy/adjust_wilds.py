#!/usr/bin/env python3
"""
Adjust reel strips in 104998.json - WILD ADJUSTMENT ONLY.

Operations:
1. For each targeted reel (Reel 2, 3, 4, 5 in specific ReelSets),
   replace 33% of Wild symbols with Low3.
2. Uses proper rounding (round() instead of floor()) so small counts 
   (e.g., 3 Wilds) result in at least 1 replacement.

Results are written to 104998_adjusted_wilds.json.
"""

from __future__ import annotations

import argparse
import re
from pathlib import Path
from random import Random
from typing import Dict, List

import json

# --- Configuration ---
TARGET_REELSETS = {"ReelSet1", "ReelSet2", "ReelSet3", "ReelSet4", "ReelSet9"}
TARGET_REELS = {"Reel2", "Reel3", "Reel4", "Reel5"}

WILD_SYMBOL = "Wild"
REPLACEMENT_SYMBOL = "Low3"
WILD_RATIO = 0.33  # 33%

NAME_PATTERN = re.compile(r"^(ReelSet\d+)(Reel\d+)$")


def strip_comments(text: str) -> str:
    """Remove // and /* */ style comments from JSON-like content."""
    result = []
    in_string = False
    string_char = ""
    i = 0
    while i < len(text):
        ch = text[i]
        if in_string:
            result.append(ch)
            if ch == "\\" and i + 1 < len(text):
                result.append(text[i + 1])
                i += 2
                continue
            if ch == string_char:
                in_string = False
            i += 1
            continue

        if ch in {'"', "'"}:
            in_string = True
            string_char = ch
            result.append(ch)
            i += 1
            continue

        if ch == "/" and i + 1 < len(text):
            nxt = text[i + 1]
            if nxt == "/":
                i += 2
                while i < len(text) and text[i] not in "\r\n":
                    i += 1
                continue
            if nxt == "*":
                i += 2
                while i + 1 < len(text) and not (text[i] == "*" and text[i + 1] == "/"):
                    i += 1
                i += 2
                continue

        result.append(ch)
        i += 1

    return "".join(result)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Adjust Wilds in 104998.")
    parser.add_argument(
        "--src",
        type=Path,
        default=Path("src/Game/Data/104998.json"),
        help="Source game data JSON file.",
    )
    parser.add_argument(
        "--dst",
        type=Path,
        default=Path("src/Game/Data/104998_adjusted_wilds.json"),
        help="Destination path for adjusted JSON.",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=None,
        help="Optional RNG seed for reproducible replacements.",
    )
    return parser.parse_args()


def calc_replacement_count(total: int, ratio: float) -> int:
    # Uses round() to ensure 3 * 0.33 = 0.99 -> 1 replacement
    return min(total, int(round(total * ratio)))


def replace_symbols(symbols: List[str], indices: List[int], count: int, value: str,
                    rng: Random) -> int:
    if count <= 0 or not indices:
        return 0
    chosen = rng.sample(indices, count)
    for idx in chosen:
        symbols[idx] = value
    return count


def adjust_reel(symbols: List[str], rng: Random) -> Dict[str, int]:
    stats = {
        "wild_to_low3": 0
    }

    # Identify all Wild positions
    wild_indices = [idx for idx, symbol in enumerate(symbols) if symbol == WILD_SYMBOL]
    
    # Calculate how many to remove (33%)
    wild_target = calc_replacement_count(len(wild_indices), WILD_RATIO)
    
    # Perform replacement
    stats["wild_to_low3"] = replace_symbols(symbols, wild_indices, wild_target, REPLACEMENT_SYMBOL, rng)

    return stats


def main() -> None:
    args = parse_args()
    rng = Random(args.seed)

    if not args.src.exists():
        print(f"Error: Source file {args.src} not found.")
        return

    # Read and clean JSON
    with args.src.open("r", encoding="utf-8") as f:
        raw = f.read()
        clean = strip_comments(raw)
        data = json.loads(clean)

    symbol_sets = data.get("SymbolSets", [])
    summaries = []

    # Process Reels
    for symbol_set in symbol_sets:
        name = symbol_set.get("Name")
        match = NAME_PATTERN.match(name or "")
        if not match:
            continue
        
        reel_set, reel_name = match.groups()
        
        # Filter Logic: Only specific ReelSets and specific Reels
        if reel_set not in TARGET_REELSETS or reel_name not in TARGET_REELS:
            continue

        symbols = symbol_set.get("Symbols", [])
        original_count = symbols.count(WILD_SYMBOL)
        
        stats = adjust_reel(symbols, rng)
        
        # Only log if changes actually happened or were checked
        summaries.append((name, original_count, stats))

    # Save Output
    if not args.dst.parent.exists():
        args.dst.parent.mkdir(parents=True, exist_ok=True)

    with args.dst.open("w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
        f.write("\n")

    # Print Summary
    print(f"Processed {len(summaries)} reel strips. Summary of Wild Adjustments:")
    print(f"{'Reel Name':<20} | {'Orig Wilds':<10} | {'Removed':<10} | {'New Wilds':<10}")
    print("-" * 55)
    
    for name, orig, stats in summaries:
        removed = stats['wild_to_low3']
        new_count = orig - removed
        print(f"{name:<20} | {orig:<10} | -{removed:<9} | {new_count:<10}")

    print("-" * 55)
    print(f"File saved as: {args.dst}")


if __name__ == "__main__":
    main()