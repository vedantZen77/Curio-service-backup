#!/usr/bin/env python3
"""
Shared utilities for RTP adjustment scripts.
"""

from __future__ import annotations

import json
import re
from pathlib import Path
from random import Random
from typing import Dict, List, Tuple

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


def load_json_with_comments(file_path: Path) -> dict:
    """Load JSON file, stripping comments first."""
    with file_path.open("r", encoding="utf-8") as f:
        raw = f.read()
        clean = strip_comments(raw)
        return json.loads(clean)


def save_json(data: dict, file_path: Path) -> None:
    """Save JSON data to file, ensuring parent directory exists."""
    if not file_path.parent.exists():
        file_path.parent.mkdir(parents=True, exist_ok=True)
    with file_path.open("w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
        f.write("\n")


def find_reel_strips(data: dict, target_reelsets: set[str] = None, 
                     target_reels: set[str] = None) -> List[Tuple[dict, str, str]]:
    """
    Find reel strips matching criteria.
    Returns list of (symbol_set_dict, reel_set_name, reel_name) tuples.
    """
    symbol_sets = data.get("SymbolSets", [])
    results = []
    
    for symbol_set in symbol_sets:
        name = symbol_set.get("Name")
        match = NAME_PATTERN.match(name or "")
        if not match:
            continue
        
        reel_set, reel_name = match.groups()
        
        if target_reelsets and reel_set not in target_reelsets:
            continue
        if target_reels and reel_name not in target_reels:
            continue
        
        results.append((symbol_set, reel_set, reel_name))
    
    return results


def calc_replacement_count(total: int, ratio: float) -> int:
    """Calculate replacement count using round() for accurate percentages."""
    return min(total, int(round(total * ratio)))


def scatter_replace(symbols: List[str], indices: List[int], count: int, 
                    value: str, rng: Random) -> int:
    """Replace symbols at random indices, scattered throughout."""
    if count <= 0 or not indices:
        return 0
    if count > len(indices):
        count = len(indices)
    chosen = rng.sample(indices, count)
    for idx in chosen:
        symbols[idx] = value
    return count


def get_symbol_indices(symbols: List[str], target_symbols: set[str]) -> List[int]:
    """Get all indices where symbols match target set."""
    return [idx for idx, symbol in enumerate(symbols) if symbol in target_symbols]


def get_symbol_count(symbols: List[str], target_symbol: str) -> int:
    """Count occurrences of a symbol."""
    return symbols.count(target_symbol)


def calculate_symbol_percentages(symbols: List[str], target_symbols: set[str] = None) -> Dict[str, float]:
    """Calculate percentage of each symbol in the strip."""
    total = len(symbols)
    if total == 0:
        return {}
    
    counts: Dict[str, int] = {}
    for symbol in symbols:
        counts[symbol] = counts.get(symbol, 0) + 1
    
    percentages: Dict[str, float] = {}
    for symbol, count in counts.items():
        if target_symbols is None or symbol in target_symbols:
            percentages[symbol] = (count / total) * 100.0
    
    return percentages

