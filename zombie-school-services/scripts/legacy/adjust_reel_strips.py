#!/usr/bin/env python3
"""
Adjust reel strips in 104463.json to tweak RTP while keeping strip lengths.

Operations:
1. For each targeted reel, replace 33% of Wild symbols with Low3.
2. Replace 30% of High1-High3 symbols split evenly into Low3 and High5.

Results are written to 104463_adjusted.json and a per-reel summary is printed.
"""

from __future__ import annotations

import argparse
import math
import re
from pathlib import Path
from random import Random
from typing import Dict, List

import json

TARGET_REELSETS = {"ReelSet1", "ReelSet2", "ReelSet3", "ReelSet4", "ReelSet9"}
TARGET_REELS = {"Reel2", "Reel3", "Reel4", "Reel5"}
HIGH_SYMBOLS = {"High1", "High2", "High3"}
LOW_SYMBOL = "Low3"
HIGH_REPLACEMENT = "High5"
WILD_SYMBOL = "Wild"
WILD_RATIO = 0.33
HIGH_RATIO = 0.30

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
    parser = argparse.ArgumentParser(description="Adjust reel strips for 104463.")
    parser.add_argument(
        "--src",
        type=Path,
        default=Path("src/Game/Data/104463.json"),
        help="Source game data JSON file.",
    )
    parser.add_argument(
        "--dst",
        type=Path,
        default=Path("src/Game/Data/104463_adjusted.json"),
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
    # UPDATED: Use round() instead of floor() so that 0.99 (3 * 0.33) becomes 1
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
        "wild_to_low3": 0,
        "high_to_low3": 0,
        "high_to_high5": 0,
    }

    # Wild replacements
    wild_indices = [idx for idx, symbol in enumerate(symbols) if symbol == WILD_SYMBOL]
    wild_target = calc_replacement_count(len(wild_indices), WILD_RATIO)
    stats["wild_to_low3"] = replace_symbols(symbols, wild_indices, wild_target, LOW_SYMBOL,
                                            rng)

    # High symbol replacements (recompute indices after wild changes)
    high_indices = [idx for idx, symbol in enumerate(symbols) if symbol in HIGH_SYMBOLS]
    high_target = calc_replacement_count(len(high_indices), HIGH_RATIO)
    if high_target > 0 and high_indices:
        chosen = rng.sample(high_indices, high_target)
        rng.shuffle(chosen)
        low3_count = high_target // 2
        high5_count = high_target - low3_count
        for idx in chosen[:low3_count]:
            symbols[idx] = LOW_SYMBOL
        for idx in chosen[low3_count:]:
            symbols[idx] = HIGH_REPLACEMENT
        stats["high_to_low3"] = low3_count
        stats["high_to_high5"] = high5_count

    return stats


def main() -> None:
    args = parse_args()
    rng = Random(args.seed)

    if not args.src.exists():
        print(f"Error: Source file {args.src} not found.")
        return

    with args.src.open("r", encoding="utf-8") as f:
        raw = f.read()
        clean = strip_comments(raw)
        data = json.loads(clean)

    symbol_sets = data.get("SymbolSets", [])
    summaries = []

    for symbol_set in symbol_sets:
        name = symbol_set.get("Name")
        match = NAME_PATTERN.match(name or "")
        if not match:
            continue
        reel_set, reel_name = match.groups()
        if reel_set not in TARGET_REELSETS or reel_name not in TARGET_REELS:
            continue

        symbols = symbol_set.get("Symbols", [])
        stats = adjust_reel(symbols, rng)
        summaries.append((name, stats))

    # Ensure parent directory exists for destination
    if not args.dst.parent.exists():
        args.dst.parent.mkdir(parents=True, exist_ok=True)

    with args.dst.open("w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
        f.write("\n")

    print(f"Adjusted {len(summaries)} reel strips. Summary:")
    for name, stats in summaries:
        print(
            f"  {name}: Wild->Low3={stats['wild_to_low3']}, "
            f"High->Low3={stats['high_to_low3']}, High->High5={stats['high_to_high5']}")


if __name__ == "__main__":
    main()