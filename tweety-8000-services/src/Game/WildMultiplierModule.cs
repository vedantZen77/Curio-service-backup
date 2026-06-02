using Anvil.Core.Engine;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Anvil.GameLogic
{
    public class WildMultiplierModule
    {
        private readonly WildMultiplierConfig _config;

        public WildMultiplierModule(WildMultiplierConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void ProcessWins(GameState state, IRandom random, IReadOnlyList<IReadOnlyPayout> payouts)
        {
            if (!_config.Enabled)
                return;

            Scratch scratch = (Scratch)state.EventScratch;
            ResetDisplayMultiplier(state, scratch);

            if (state.Stage.Name != "BaseGame")
                return;

            if (payouts == null || payouts.Count == 0)
                return;

            int processedCount = scratch.WildMultiplierProcessedPayoutCount;
            scratch.CurrentWildMultiplier = 1;

            if (processedCount >= payouts.Count)
                return;

            List<IReadOnlyPayout> newPayouts = payouts.Skip(processedCount).ToList();
            if (newPayouts.Count == 0)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            List<IReadOnlyPayout> winningPayouts = newPayouts.Where(p => p.Amount > 0).ToList();
            if (winningPayouts.Count == 0)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            SymbolConfig wildSymbol = _config.GetWildSymbol();
            if (wildSymbol == null)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            List<DisplayItem> wildDisplayItems = state.Display.MatchSymbolFlags(wildSymbol.Flags);
            if (wildDisplayItems == null || wildDisplayItems.Count == 0)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            HashSet<int> wildPositions = new HashSet<int>(wildDisplayItems.Select(item => item.Index));

            List<IReadOnlyPayout> payoutsWithWild = winningPayouts
                .Where(p => p.Indexes != null && p.Indexes.Any(index => wildPositions.Contains(index)))
                .ToList();

            if (payoutsWithWild.Count == 0)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            int multiplier = _config.GetRandomMultiplier(random);
            if (multiplier <= 1)
            {
                scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
                scratch.CurrentWildMultiplier = 1;
                return;
            }

            foreach (IReadOnlyPayout payout in payoutsWithWild)
            {
                ApplyMultiplierToPayout(payout, multiplier);
            }

            scratch.WildMultiplierProcessedPayoutCount = payouts.Count;
            scratch.CurrentWildMultiplier = multiplier;

            int delta = multiplier - 1;
            if (delta != 0)
            {
                state.ModifyMultiplier(delta);
                scratch.WildMultiplierDelta = delta;
            }

            UpdateSpinDisplayMultiplier(state, multiplier);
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

        private static void UpdateSpinDisplayMultiplier(GameState state, int multiplier)
        {
            if (state == null)
                return;

            object stage = state.Stage;
            if (stage == null)
                return;

            object spinsObj = GetMemberValue(stage, "Spins");
            if (spinsObj is IEnumerable enumerable)
            {
                object lastSpin = null;
                foreach (object spin in enumerable)
                {
                    lastSpin = spin;
                }

                if (lastSpin != null)
                {
                    SetMultiplierOnSpin(lastSpin, multiplier);
                }
            }

            object currentSpin = GetMemberValue(stage, "CurrentSpin");
            if (currentSpin != null)
            {
                SetMultiplierOnSpin(currentSpin, multiplier);
            }
        }

        private static void SetMultiplierOnSpin(object target, int multiplier)
        {
            if (target == null)
                return;

            SetMemberValue(target, "Multiplier", multiplier);
        }

        private static object GetMemberValue(object target, string memberName)
        {
            if (target == null)
                return null;

            Type targetType = target.GetType();
            PropertyInfo property = targetType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
            {
                try
                {
                    return property.GetValue(target, null);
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
                    return field.GetValue(target);
                }
                catch
                {
                }
            }

            return null;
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
            if (scratch.WildMultiplierDelta != 0)
            {
                state.ModifyMultiplier(-scratch.WildMultiplierDelta);
                scratch.WildMultiplierDelta = 0;
            }

            UpdateSpinDisplayMultiplier(state, 1);
        }

        public void Reset(GameState state)
        {
            if (!_config.Enabled)
                return;

            Scratch scratch = (Scratch)state.EventScratch;
            ResetDisplayMultiplier(state, scratch);
            scratch.WildMultiplierProcessedPayoutCount = 0;
            scratch.CurrentWildMultiplier = 1;
        }
    }
}