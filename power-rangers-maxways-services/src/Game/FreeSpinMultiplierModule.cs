using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
 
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
            if (scratch != null)
            {
                scratch.AppliedWildMultiplier = 1;
            }
            ResetDisplayMultiplier(state, scratch);
 
            List<IReadOnlyPayout> winningPayouts = payouts.Where(p => p.Amount > 0).ToList();
            if (winningPayouts.Count == 0)
                return;
 
            // Count total winning symbols for multiplier calculation
            int totalWinningSymbols = CountWinningSymbols(state, winningPayouts);
            if (totalWinningSymbols == 0)
                return;
 
            int multiplier = totalWinningSymbols; // Multiplier = number of winning symbols

            // Double the multiplier when the 2nd buy feature option (index 1) is active
            bool doubleMultiplierActive = false;
            try
            {
                string doubleMultiplierFlag = state.InGameProgress?.Get("BuyFeatureDoubleMultiplier");
                doubleMultiplierActive = string.Equals(doubleMultiplierFlag, "1", StringComparison.Ordinal);
            }
            catch
            {
                // InGameProgress may not be available; default to no doubling
            }

            if (doubleMultiplierActive)
            {
                multiplier *= 2;
            }

#if DEBUG
            //System.Diagnostics.Debug.WriteLine($"[FreeSpinMultiplier] Total winning symbols: {totalWinningSymbols}, doubleMultiplier: {doubleMultiplierActive}, applying {multiplier}x multiplier");
#endif
 
            if (scratch != null)
            {
                scratch.AppliedWildMultiplier = multiplier;
            }
 
            foreach (IReadOnlyPayout payout in winningPayouts)
            {
                long originalAmount = payout.Amount;
                ApplyMultiplierToPayout(payout, multiplier);
#if DEBUG
                //System.Diagnostics.Debug.WriteLine($"[FreeSpinMultiplier] Payout updated: {originalAmount} -> {payout.Amount} (multiplier: {multiplier})");
#endif
            }
        }
 
        private int CountWinningSymbols(GameState state, IReadOnlyList<IReadOnlyPayout> winningPayouts)
        {
            if (state?.Display == null || winningPayouts == null || winningPayouts.Count == 0)
                return 0;
 
            HashSet<int> winningPositions = new HashSet<int>();
           
            // Collect all winning positions from payouts
            foreach (var payout in winningPayouts)
            {
                if (payout.Indexes != null)
                {
                    foreach (int index in payout.Indexes)
                    {
                        winningPositions.Add(index);
                    }
                }
            }
 
            return winningPositions.Count;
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

            if (state?.EventScratch is Scratch scratch)
            {
                scratch.AppliedWildMultiplier = 1;
                scratch.WildMultiplierDelta = 0;
            }
        }
    }
}