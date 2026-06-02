using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
 
namespace Anvil.GameLogic
{
    public class FreeSpinMultiplierModule
    {
        private readonly FreeSpinMultiplierConfig _config;
 
        public FreeSpinMultiplierModule(FreeSpinMultiplierConfig config)  // Updated constructor
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }
 
        public void ProcessWins(GameState state, IRandom random, IReadOnlyList<IReadOnlyPayout> payouts)
        {
            if (state == null || payouts == null || payouts.Count == 0)
                return;

            if (!_config.Enabled)
                return;

            string stageName = state.Stage?.Name;
            if (string.IsNullOrWhiteSpace(stageName))
                return;

            bool isFreeSpinStage = IsFreeSpinStage(stageName);
            if (!isFreeSpinStage)
                return;

            Scratch scratch = (Scratch)state.EventScratch;
            ResetDisplayMultiplier(state, scratch);

            List<IReadOnlyPayout> winningPayouts = payouts.Where(p => p.Amount > 0).ToList();
            if (winningPayouts.Count == 0)
                return;

            // Contribution = sum of each win's "size" (the N in "NxSymbol", e.g. 3 for 3xLow2, 4 for 4xLow4).
            int totalWinningSymbols = SumWinSizesFromPayouts(winningPayouts);

            // Only second buy option (option 1) uses persistent cumulative multiplier. Option 0 uses per-spin only (multiplier = this spin's win size).
            bool secondBuyOption = string.Equals(state.InGameProgress?.Get("BuyFeatureDoubleMultiplier"), "1", StringComparison.Ordinal);
            int multiplier;
            if (secondBuyOption)
            {
                // Persistent cumulative: read from Tokens, add this round's win sizes, store back. Cleared in Reset() when FS session ends.
                long cumulativeMultiplier = state.Tokens?.Get(Token.FreeSpinCumulativeMultiplier) ?? 0L;
                cumulativeMultiplier += totalWinningSymbols;
                if (state.Tokens != null)
                    state.Tokens.Set(Token.FreeSpinCumulativeMultiplier, cumulativeMultiplier);
                multiplier = (int)cumulativeMultiplier;
            }
            else
            {
                // Option 0 or triggered FS: multiplier = this spin's win size only (no accumulation).
                multiplier = totalWinningSymbols;
            }

            if (multiplier <= 0)
                return;

            if (scratch != null)
                scratch.AppliedWildMultiplier = multiplier;

#if DEBUG
            System.Diagnostics.Debug.WriteLine($"[FreeSpinMultiplier] Total winning symbols this spin: {totalWinningSymbols}, cumulative: {multiplier}x");
#endif

            foreach (IReadOnlyPayout payout in winningPayouts)
            {
                long originalAmount = payout.Amount;
                ApplyMultiplierToPayout(payout, multiplier);
#if DEBUG
                System.Diagnostics.Debug.WriteLine($"[FreeSpinMultiplier] Payout updated: {originalAmount} -> {payout.Amount} (multiplier: {multiplier})");
#endif
            }
        }
 
        /// <summary>
        /// Sum of each payout's win size (the N in "NxSymbol" from Reason). Ensures 3xLow5 adds 3, 4xLow4 adds 4,
        /// regardless of how many positions/indexes the payout has (e.g. wilds can increase positions but not the "N").
        /// </summary>
        private static int SumWinSizesFromPayouts(IReadOnlyList<IReadOnlyPayout> winningPayouts)
        {
            if (winningPayouts == null || winningPayouts.Count == 0)
                return 0;
            int sum = 0;
            foreach (var payout in winningPayouts)
            {
                int n = GetWinSizeFromReason(payout.Reason);
                if (n <= 0 && payout.Indexes != null)
                    n = payout.Indexes.Count;
                sum += n;
            }
            return sum;
        }

        /// <summary>
        /// Parses the leading "Nx" from reason (e.g. "3xLow2 (Wild x5)" -> 3, "4xLow4" -> 4). Returns 0 if no match.
        /// </summary>
        private static int GetWinSizeFromReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return 0;
            var m = Regex.Match(reason.Trim(), @"^(\d+)x", RegexOptions.IgnoreCase);
            return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : 0;
        }
 
        private static bool IsFreeSpinStage(string stageName)
        {
            if (string.IsNullOrWhiteSpace(stageName))
                return false;

            // Only the standard FreeSpins stage is supported now.
            return string.Equals(stageName, "FreeSpins", StringComparison.OrdinalIgnoreCase);
        }
 
        private static void ApplyMultiplierToPayout(IReadOnlyPayout payout, int multiplier)
        {
            long originalAmount = payout.Amount;
            long newAmount = originalAmount * multiplier;
 
            SetMemberValue(payout, "Amount", newAmount);
 
            string existingReason = payout.Reason ?? string.Empty;
            if (existingReason.IndexOf("Wild x", StringComparison.OrdinalIgnoreCase) < 0)
            {
                string updatedReason = string.IsNullOrEmpty(existingReason)
                    ? "Wild x" + multiplier
                    : existingReason + " (Wild x" + multiplier + ")";
                SetMemberValue(payout, "Reason", updatedReason);
            }
 
            int existingMultiplier = payout.Multiplier;
            int updatedMultiplier = existingMultiplier <= 0 ? multiplier : existingMultiplier * multiplier;
            SetMemberValue(payout, "Multiplier", updatedMultiplier);
        }
 
        private static void SetMemberValue(object target, string memberName, object value)
        {
            if (target == null)
                return;
 
            Type targetType = target.GetType();
            PropertyInfo property = targetType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null && property.CanWrite)
            {
                try
                {
                    object converted = ConvertTo(property.PropertyType, value);
                    property.SetValue(target, converted, null);
                    return;
                }
                catch
                {
                }
            }
 
            FieldInfo field = targetType.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                try
                {
                    object converted = ConvertTo(field.FieldType, value);
                    field.SetValue(target, converted);
                }
                catch
                {
                }
            }
        }
 
        private static object ConvertTo(Type targetType, object value)
        {
            if (value == null)
                return null;
 
            if (targetType.IsAssignableFrom(value.GetType()))
                return value;
 
            return Convert.ChangeType(value, targetType);
        }
 
        private static void ResetDisplayMultiplier(GameState state, Scratch scratch)
        {
            if (scratch != null)
            {
                scratch.WildMultiplierDelta = 0;
                scratch.AppliedWildMultiplier = 1; // Reset to default (1) for each new round
            }
        }
 
        public void Reset(GameState state)
        {
            if (!_config.Enabled)
                return;

            if (state?.Tokens != null)
                state.Tokens.Set(Token.FreeSpinCumulativeMultiplier, 0L);

            if (state?.EventScratch is Scratch scratch)
            {
                scratch.AppliedWildMultiplier = 1;
                scratch.WildMultiplierDelta = 0;
            }
        }
    }
}