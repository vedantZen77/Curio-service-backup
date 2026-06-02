#!/usr/bin/env python3
"""
Distribute Scatter and MultiplierBomb evenly across ReelSet5, ReelSet6, ReelSet7.
Removes the current pair at the start and inserts both symbols at equal intervals
so they appear in equal proportion throughout each strip.
"""

from __future__ import annotations

import sys
from pathlib import Path

# Add scripts directory to path
sys.path.insert(0, str(Path(__file__).parent))

import json
import re
from rtp_utils import save_json  # noqa: E402


def load_json_with_comments(file_path: Path) -> dict:
    """Load JSON, strip // comments and fix trailing commas."""
    text = file_path.read_text(encoding="utf-8")
    # Remove // line comments
    text = re.sub(r"//[^\r\n]*", "", text)
    # Remove trailing commas before ] or }
    text = re.sub(r",(\s*[}\]])", r"\1", text)
    return json.loads(text)

# Use absolute path relative to script location
SCRIPT_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = SCRIPT_DIR.parent
INPUT_FILE = PROJECT_ROOT / "src/Game/Data/104463.json"
TARGET_REELSETS = {"ReelSet5", "ReelSet6", "ReelSet7"}
# Number of pairs to insert (Scatter + MultiplierBomb) spread across the strip
NUM_PAIRS = 12  # So we get 12*2 + 2 (at start) = 26 special symbols per reel


def distribute_symbols(symbols: list[str]) -> list[str]:
    """Redistribute so Scatter and MultiplierBomb are at equal intervals."""
    if len(symbols) < 2 or symbols[0] != "Scatter" or symbols[1] != "MultiplierBomb":
        return symbols
    # Remove the leading Scatter, MultiplierBomb
    rest = symbols[2:]
    n = len(rest)
    if n == 0:
        return symbols
    # Insert NUM_PAIRS pairs at evenly spaced positions (so total 2 + NUM_PAIRS*2 symbols)
    # Positions for insertion: after index step-1, 2*step-1, 3*step-1, ...
    # step such that we have NUM_PAIRS insertions: step = n // (NUM_PAIRS + 1)
    step = max(1, n // (NUM_PAIRS + 1))
    insert_positions = [min((i + 1) * step - 1, n - 1) for i in range(NUM_PAIRS)]
    # Insert in reverse order so indices don't shift
    result = list(rest)
    for pos in reversed(insert_positions):
        result.insert(pos, "MultiplierBomb")
        result.insert(pos, "Scatter")
    # Prepend the original leading pair so we still have Scatter/MultiplierBomb at start
    return ["Scatter", "MultiplierBomb"] + result


def main() -> None:
    if not INPUT_FILE.exists():
        print(f"Error: {INPUT_FILE} not found.")
        sys.exit(1)
    data = load_json_with_comments(INPUT_FILE)
    symbol_sets = data.get("SymbolSets", [])
    updated = 0
    for item in symbol_sets:
        name = item.get("Name") or ""
        if not any(name.startswith(rs) for rs in TARGET_REELSETS):
            continue
        syms = item.get("Symbols", [])
        if not syms:
            continue
        new_syms = distribute_symbols(syms)
        if new_syms != syms:
            item["Symbols"] = new_syms
            updated += 1
            sc = new_syms.count("Scatter")
            mb = new_syms.count("MultiplierBomb")
            print(f"  {name}: {len(syms)} -> {len(new_syms)} symbols, Scatter={sc}, MultiplierBomb={mb}")
    if updated:
        save_json(data, INPUT_FILE)
        print(f"\nUpdated {updated} reel strips in {INPUT_FILE}")
    else:
        print("No matching reel strips found or no changes needed.")


if __name__ == "__main__":
    main()
