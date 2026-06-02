# RTP Adjustment Scripts

This directory contains Python scripts for adjusting RTP (Return to Player) in slot game configurations.

## Quick Start

1. **Edit the configuration** in the script file (at the top, marked with `# CONFIGURATION`)
2. **Run the script** from the project root directory:
   ```bash
   python scripts/script_name.py
   ```
3. **Check the output** - results are saved to a new JSON file with a descriptive name

## Scripts Overview

### 1. `adjust_megaways_weights.py`
Adjusts MegawaysConfig weights for the last 3 density lengths (6, 7, 8).

**Configuration:**
- `PERCENT_CHANGE`: Percentage to adjust (positive = increase Strong, negative = decrease Weak)
- `TARGET_DISPLAYS`: Which displays to adjust (None = all)

**Example:**
```python
PERCENT_CHANGE = 2.0  # Increase Strong weights by 2%
TARGET_DISPLAYS = ["ReelSet1", "ReelSet2"]
```

**Output:** `104998_megaways_adjusted.json`

---

### 2. `replace_symbol_generic.py`
Replaces one symbol with another at a specified percentage.

**Configuration:**
- `SOURCE_SYMBOL`: Symbol to find (e.g., "Wild")
- `REPLACEMENT_SYMBOL`: Symbol to replace with (e.g., "Low3")
- `REPLACEMENT_PERCENT`: Percentage to replace (0-100)
- `TARGET_REELSETS`: Which reel sets to target
- `TARGET_REELS`: Which reels to target

**Example:**
```python
SOURCE_SYMBOL = "Wild"
REPLACEMENT_SYMBOL = "Low3"
REPLACEMENT_PERCENT = 33.0
TARGET_REELSETS = {"ReelSet1", "ReelSet2"}
TARGET_REELS = {"Reel2", "Reel3", "Reel4", "Reel5"}
```

**Output:** `104998_wild_to_low3.json`

---

### 3. `replace_multiple_symbols.py`
Replaces multiple symbols at once with different ratios (atomic operation).

**Configuration:**
- `REPLACEMENTS`: List of replacement rules
- `TARGET_REELSETS`: Which reel sets to target
- `TARGET_REELS`: Which reels to target

**Example:**
```python
REPLACEMENTS = [
    {
        "source": "Wild",
        "replacement": "Low3",
        "percent": 33.0
    },
    {
        "source": ["High1", "High2", "High3"],
        "replacement": ["Low3", "High5"],
        "percent": 30.0,
        "split_ratio": [0.5, 0.5]  # 50% to Low3, 50% to High5
    }
]
```

**Output:** `104998_multiple_replacements.json`

---

### 4. `adjust_to_target_percentages.py`
Adjusts reel strips to match target symbol percentages.

**Configuration:**
- `TARGET_PERCENTAGES`: Dict of symbol -> target percentage (0-100)
- `TOLERANCES`: Dict of symbol -> tolerance (default ±1.0%)
- `MAX_ITERATIONS`: Maximum adjustment iterations (default 10)
- `TARGET_REELSETS`: Which reel sets to target
- `TARGET_REELS`: Which reels to target

**Example:**
```python
TARGET_PERCENTAGES = {
    "Scatter": 2.0,
    "Wild": 1.5,
}
TOLERANCES = {
    "Scatter": 0.5,
    "Wild": 0.3,
}
```

**Output:** `104998_target_percentages.json`

---

## Common Configuration Options

All scripts support:
- `INPUT_FILE`: Source JSON file path (default: `src/Game/Data/104998.json`)
- `OUTPUT_FILE`: Output file path (default: auto-generated based on script)
- `SEED`: Random seed for reproducibility (None = random)

## Output File Naming

Output files are automatically named based on the script and configuration:
- `adjust_megaways_weights.py` → `104998_megaways_adjusted.json`
- `replace_symbol_generic.py` → `104998_{source}_to_{replacement}.json`
- `replace_multiple_symbols.py` → `104998_multiple_replacements.json`
- `adjust_to_target_percentages.py` → `104998_target_percentages.json`

You can override by setting `OUTPUT_FILE` in the configuration.

## Notes

- All scripts preserve the original file structure and strip lengths
- Replacements are randomly scattered to avoid clustering
- Scripts handle JSON files with comments (`//` and `/* */`)
- Original `104998.json` is never modified - always creates new files

