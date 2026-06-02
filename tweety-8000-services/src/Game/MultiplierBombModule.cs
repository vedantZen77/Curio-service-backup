using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic
{
    public class MultiplierBombModule
    {
        private readonly MultiplierBombConfig _config;

        public MultiplierBombModule(MultiplierBombConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void Reset(GameState state)
        {
            if (!_config.Enabled || state == null)
                return;

            if (state.EventScratch is Scratch scratch)
            {
                scratch.MultiplierBombPositions?.Clear();
                scratch.MultiplierBombAppliedTotal = 0;
                scratch.MultiplierBombAccumulatedWin = 0;
            }

            state.Tokens.Set(Token.MultiplierBombTotal, 0);
            state.Tokens.Set(Token.MultiplierBombCount, 0);
            state.InGameProgress?.Set(IGP.MultiplierBombData, string.Empty);
        }

        /// <summary>
        /// Tracks all multiplier bomb symbols on the display for win calculation.
        /// Includes both the base trigger symbol (id 10) and identity symbols (e.g. MultiplierBomb4x, MultiplierBomb5x)
        /// so that bombs that land after a cascade are counted. Every bomb visible on the winning reelset is included.
        /// </summary>
        public void TrackBombs(GameState state, IRandom rng)
        {
            if (!_config.Enabled || state == null || rng == null || state.Display == null)
                return;

            if (!(state.EventScratch is Scratch scratch))
                return;

            if (scratch.MultiplierBombPositions == null)
            {
                scratch.MultiplierBombPositions = new Dictionary<int, int>();
            }

            bool isSuperMode = IsSuperMode(state);
            var activeIndexes = new HashSet<int>();

            // Consider every bomb symbol: trigger (base) and all identity symbols (MultiplierBomb2x, 4x, 5x, etc.).
            // This ensures bombs that drop in after a cascade are tracked and included in the win value calculation.
            foreach (SymbolConfig bombSymbol in _config.GetAllBombSymbols())
            {
                if (bombSymbol == null)
                    continue;

                List<DisplayItem> matches = state.Display.MatchSymbol(bombSymbol);
                if (matches == null)
                    continue;

                foreach (DisplayItem bomb in matches)
                {
                    activeIndexes.Add(bomb.Index);

                    if (scratch.MultiplierBombPositions.ContainsKey(bomb.Index))
                        continue; // already have a value (e.g. from earlier cascade)

                    int? multForSymbol = _config.GetMultiplierForSymbol(bombSymbol);
                    int value = (multForSymbol == null || multForSymbol == 0)
                        ? _config.GetRandomMultiplier(rng, isSuperMode)
                        : multForSymbol.Value;

                    scratch.MultiplierBombPositions[bomb.Index] = value;
                }
            }

            if (activeIndexes.Count == 0)
            {
                state.Tokens.Set(Token.MultiplierBombCount, 0);
                state.Tokens.Set(Token.MultiplierBombTotal, 0);
                state.InGameProgress?.Set(IGP.MultiplierBombData, string.Empty);
                return;
            }

            // Prune stale indexes: remove any tracked position that no longer has a bomb on display.
            List<int> trackedIndexes = scratch.MultiplierBombPositions.Keys.ToList();
            foreach (int idx in trackedIndexes)
            {
                if (!activeIndexes.Contains(idx))
                    scratch.MultiplierBombPositions.Remove(idx);
            }

            UpdateFrontendState(state, scratch.MultiplierBombPositions);
        }

        public void ApplyMultiplierBombs(GameState state, IReadOnlyList<IReadOnlyPayout> payouts)
        {
            if (!_config.Enabled || state == null || payouts == null)
                return;

            if (!(state.EventScratch is Scratch scratch))
                return;

            Dictionary<int, int> bombs = scratch.MultiplierBombPositions;
            if (bombs == null || bombs.Count == 0)
            {
                state.Tokens.Set(Token.MultiplierBombTotal, 0);
                state.Tokens.Set(Token.MultiplierBombCount, 0);
                state.InGameProgress?.Set(IGP.MultiplierBombData, string.Empty);
                return;
            }

            long currentRoundWin = payouts.Where(p => p.Amount > 0).Sum(p => p.Amount);
            if (currentRoundWin > 0)
            {
                scratch.MultiplierBombAccumulatedWin += currentRoundWin;
            }

            int totalBombMultiplier = bombs.Values.Sum();
            if (totalBombMultiplier <= 0 || scratch.MultiplierBombAppliedTotal > 0)
            {
                return;
            }

            // If this round still has wins, the tumble sequence is still active.
            if (currentRoundWin > 0)
            {
                UpdateFrontendState(state, bombs);
                return;
            }

            // currentRoundWin == 0 means tumble sequence ended.
            long totalSequenceRawWin = scratch.MultiplierBombAccumulatedWin;
            if (totalSequenceRawWin <= 0)
            {
                UpdateFrontendState(state, bombs);
                return;
            }

            long bonusAmount = totalSequenceRawWin * Math.Max(0, totalBombMultiplier - 1);
            if (bonusAmount > 0 && !(scratch.SuppressMultiplierBombPayoutForUnitTest))
            {
                List<int> bombIndexes = bombs.Keys.OrderBy(x => x).ToList();
                state.AddPayout(
                    -1,
                    bonusAmount,
                    $"MultiplierBomb x{totalBombMultiplier}",
                    bombIndexes,
                    0,
                    totalBombMultiplier,
                    -1,
                    "",
                    1);
            }

            scratch.MultiplierBombAppliedTotal = totalBombMultiplier;
            scratch.MultiplierBombAccumulatedWin = 0;
            state.Tokens.Set(Token.MultiplierBombTotal, totalBombMultiplier);
            state.Tokens.Set(Token.MultiplierBombCount, bombs.Count);
            state.InGameProgress?.Set(IGP.MultiplierBombData, BuildBombDataString(bombs));
        }

        /// <summary>
        /// Replaces generic MultiplierBomb symbols on the display with their
        /// per-multiplier identity symbols (e.g. MultiplierBomb25x).
        /// Must be called after TrackBombs() so that scratch.MultiplierBombPositions is populated.
        /// </summary>
        public void ReplaceSymbolsWithMultiplierIdentity(GameState state)
        {
            if (!_config.Enabled || state == null || state.Display == null)
                return;

            if (!(state.EventScratch is Scratch scratch))
                return;

            Dictionary<int, int> bombs = scratch.MultiplierBombPositions;
            if (bombs == null || bombs.Count == 0)
                return;

            foreach (var kvp in bombs)
            {
                int displayIndex = kvp.Key;
                int multiplierValue = kvp.Value;

                SymbolConfig replacementSymbol = _config.GetSymbolForMultiplier(multiplierValue);
                if (replacementSymbol == null)
                    continue;

                DisplayItem item = state.Display.GetItem(displayIndex);
                if (item != null)
                {
                    item.SetBaseSymbol(replacementSymbol);
                }
            }
        }

        private static bool IsSuperMode(GameState state)
        {
            try
            {
                string flag = state.InGameProgress?.Get("BuySuperFreeSpins");
                return string.Equals(flag, "1", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static void UpdateFrontendState(GameState state, Dictionary<int, int> bombs)
        {
            int count = bombs?.Count ?? 0;
            int total = bombs?.Values.Sum() ?? 0;

            state.Tokens.Set(Token.MultiplierBombCount, count);
            state.Tokens.Set(Token.MultiplierBombTotal, total);
            state.InGameProgress?.Set(IGP.MultiplierBombData, BuildBombDataString(bombs));
        }

        private static string BuildBombDataString(Dictionary<int, int> bombs)
        {
            if (bombs == null || bombs.Count == 0)
                return string.Empty;

            return string.Join(",", bombs.OrderBy(k => k.Key).Select(kvp => $"{kvp.Key}:{kvp.Value}"));
        }
    }
}
