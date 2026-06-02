using Anvil.GameLogic.Config;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Random;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic
{
    public class FreeSpinModule
    {
        private FeaturesConfig _features;
        private static readonly BindingFlags DisplayItemBindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly PropertyInfo DisplayItemSymbolProperty = typeof(DisplayItem).GetProperty("Symbol", DisplayItemBindingFlags);
        private static readonly PropertyInfo DisplayItemBaseSymbolProperty = typeof(DisplayItem).GetProperty("BaseSymbol", DisplayItemBindingFlags);
        private static readonly FieldInfo DisplayItemSymbolField = typeof(DisplayItem).GetFields(DisplayItemBindingFlags).FirstOrDefault(f => typeof(SymbolConfig).IsAssignableFrom(f.FieldType) && f.Name.IndexOf("symbol", StringComparison.OrdinalIgnoreCase) >= 0 && f.Name.IndexOf("base", StringComparison.OrdinalIgnoreCase) < 0);
        private static readonly FieldInfo DisplayItemBaseSymbolField = typeof(DisplayItem).GetFields(DisplayItemBindingFlags).FirstOrDefault(f => typeof(SymbolConfig).IsAssignableFrom(f.FieldType) && f.Name.IndexOf("base", StringComparison.OrdinalIgnoreCase) >= 0);

        public FreeSpinModule(FeaturesConfig features)
        {
            this._features = features;
        }

        public bool TryTrigger(IGameEventData evt, GameState st, FreeSpinsConfig config)
        {
            if (!this._features.FreeSpinsEnabled)
            {
                return false;
            }
            if (config == null || config.TriggerSymbol == null)
            {
                return false;
            }
            List<DisplayItem> displayItems = st.Display.MatchSymbolFlags(config.TriggerSymbol.Flags);
            int count = displayItems.Count;
            if (count < config.SymbolsRequiredForTrigger)
            {
                return false;
            }
            List<int> list = (
                from x in displayItems
                select x.Index).ToList<int>();
            // Skip duplicate payout line when paytable already paid for scatter (e.g. BaseTable Scatter group)
            if (!CurrentRoundAlreadyHasScatterPay(st))
            {
                st.AddPayout(-1, (long)0, string.Format("{0}x{1}", list.Count, config.TriggerSymbol.Name), list, 0, 1, -1, "", 1);
            }
            int symbolsRequiredForTrigger = count - config.SymbolsRequiredForTrigger;
            int triggerSpins = config.TriggerSpins + symbolsRequiredForTrigger * config.ExtraTriggerSpinsPerSymbol;
            st.AddFreeSpins(triggerSpins, config.StageIndex);
            return true;
        }

        public bool TryTrigger(IGameEventData evt, GameState st, StageConfig stageConfig, IRandom rng)
        {
            if (!this._features.FreeSpinsEnabled)
            {
                return false;
            }
            if (stageConfig == null || stageConfig.FreeSpinsConfigs == null || stageConfig.FreeSpinsConfigs.Count == 0)
            {
                return false;
            }

            // Clear any pending choice metadata before evaluating this spin
            st.Tokens.Set(Token.PendingFreeSpinsStage, 0);

            // Compute counts used by all rules
            // Use the first rule's trigger symbol flags (Scatter) to count total scatters (includes SuperScatter)
            FreeSpinsConfig firstRule = stageConfig.FreeSpinsConfigs[0];
            int totalScatterCount = st.Display.MatchSymbolFlags(firstRule.TriggerSymbol.Flags).Count;

            // Identify super scatter symbol if any rule references it
            SymbolConfig superScatterSymbol = null;
            foreach (FreeSpinsConfig rule in stageConfig.FreeSpinsConfigs)
            {
                if (rule.SecondaryTriggerSymbol != null)
                {
                    superScatterSymbol = rule.SecondaryTriggerSymbol;
                    break;
                }
                // Heuristic: if a rule's TriggerSymbol is a specific symbol (like SuperScatter), prefer that as super symbol
                if (rule.TriggerSymbol != null && !string.IsNullOrWhiteSpace(rule.TriggerSymbol.Name) && rule.TriggerSymbol.Name.IndexOf("SuperScatter", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    superScatterSymbol = rule.TriggerSymbol;
                    break;
                }
            }
            int superScatterCount = 0;
            if (superScatterSymbol != null)
            {
                superScatterCount = st.Display.MatchSymbol(superScatterSymbol).Count;
            }

            // Select rule by priority: Max -> Super -> Normal
            FreeSpinsConfig selected = null;

            // Max: rule with TriggerSymbol being the super scatter symbol and threshold met
            if (superScatterSymbol != null)
            {
                FreeSpinsConfig maxRule = stageConfig.FreeSpinsConfigs.FirstOrDefault(r => r.SecondaryTriggerSymbol == null && r.TriggerSymbol == superScatterSymbol);
                if (maxRule != null && superScatterCount >= maxRule.SymbolsRequiredForTrigger)
                {
                    selected = maxRule;
                }
            }

            // Super: rule requiring both total scatters and minimum super scatters
            if (selected == null)
            {
                FreeSpinsConfig superRule = stageConfig.FreeSpinsConfigs.FirstOrDefault(r => r.SecondaryTriggerSymbol != null);
                if (superRule != null)
                {
                    if (totalScatterCount >= superRule.SymbolsRequiredForTrigger && superScatterCount >= Math.Max(1, superRule.MinimumSecondarySymbolCountForTrigger))
                    {
                        selected = superRule;
                    }
                }
            }

            // Normal: rule requiring only total scatter count
            if (selected == null)
            {
                FreeSpinsConfig normalRule = stageConfig.FreeSpinsConfigs.FirstOrDefault(r => r.SecondaryTriggerSymbol == null && (superScatterSymbol == null || r.TriggerSymbol != superScatterSymbol));
                if (normalRule != null && totalScatterCount >= normalRule.SymbolsRequiredForTrigger)
                {
                    selected = normalRule;
                }
            }

            if (selected == null)
            {
                return false;
            }

            // Build payout highlight list based on selected rule's trigger symbol flags
            List<DisplayItem> displayItems = st.Display.MatchSymbolFlags(selected.TriggerSymbol.Flags);
            List<int> highlight = (
                from x in displayItems
                select x.Index).ToList<int>();
            // Award scatter payout from StageConfig if configured (counts ALL scatters by flag).
            // Skip adding a payout line when paytable already paid for scatter (e.g. BaseTable Scatter group).
            if (!CurrentRoundAlreadyHasScatterPay(st))
            {
                long scatterPayoutAmount = 0;
                string payoutSymbolName = ResolveScatterPayoutSymbolName(displayItems, selected.TriggerSymbol);
                int multiplier = stageConfig.GetScatterPayoutMultiplier(payoutSymbolName, totalScatterCount);
                if (multiplier > 0)
                {
                    long payoutBet = ResolvePayoutBet(st);
                    scatterPayoutAmount = (long)multiplier * payoutBet;
                }
                st.AddPayout(-1, scatterPayoutAmount, string.Format("{0}xScatter", totalScatterCount), highlight, 0, 1, -1, "", 1);
            }

            int extraSymbols = Math.Max(0, totalScatterCount - selected.SymbolsRequiredForTrigger);
            int triggerSpins = selected.TriggerSpins + extraSymbols * selected.ExtraTriggerSpinsPerSymbol;

            bool useChoice = selected.EnableChoice;

            // Apply Super-specific density-based boosts
            if (!useChoice && selected.SecondaryTriggerSymbol != null)
            {
                // Extra free spins 1..10 roll
                if (selected.ExtraFreeSpinsWeights != null)
                {
                    List<int> values2 = new List<int>();
                    List<uint> weights2 = new List<uint>();
                    for (int i = 0; i < selected.ExtraFreeSpinsWeights.Count; i++)
                    {
                        values2.Add(i + 1);
                        weights2.Add((uint)Math.Max(0, selected.ExtraFreeSpinsWeights[i]));
                    }
                    WeightedSet<int> set2 = new WeightedSet<int>(values2, weights2);
                    int rolledExtra = set2.GetItem(rng, "super fs extra spins");
                    triggerSpins += rolledExtra;
                }
            }

            if (useChoice)
            {
                st.Tokens.Set(Token.PendingFreeSpinsStage, (long)selected.StageIndex);
                st.AwardBonusGame("FreeSpinsChoice");
            }
            else
            {
                st.AddFreeSpins(triggerSpins, selected.StageIndex);
            }
            return true;
        }

        /// <summary>
        /// Returns true if the current round already has a Scatter payout (from the paytable).
        /// Used to avoid adding a duplicate payout line when the processor already paid for scatter.
        /// </summary>
        private static bool CurrentRoundAlreadyHasScatterPay(GameState st)
        {
            if (st.SpinResults == null || st.SpinResults.Count == 0)
            {
                return false;
            }
            IReadOnlyList<IReadOnlyPayout> payouts = st.GetPayouts();
            if (payouts == null)
            {
                return false;
            }
            return payouts.Any(p => p.Type == WinResultType.Scatter);
        }

        internal void UpdateMultiplier(GameState st, StageConfig config, IReadOnlyList<IReadOnlyPayout> payouts)
        {
            if (payouts.Count > 0)
            {
                if (payouts.Sum<IReadOnlyPayout>((IReadOnlyPayout x) => x.Amount) > (long)0)
                {
                    st.ModifyMultiplier(config.MultiplierIncreaseValuePerCollapse);
                }
            }
        }

        private static long ResolvePayoutBet(GameState st)
        {
            if (st?.Bet == null)
            {
                return 0;
            }

            if (st.Bet.BaseWager > 0)
            {
                return st.Bet.BaseWager;
            }

            if (st.Bet.TotalWager > 0)
            {
                return st.Bet.TotalWager;
            }

            return 0;
        }

        private static string ResolveScatterPayoutSymbolName(List<DisplayItem> displayItems, SymbolConfig fallbackSymbol)
        {
            if (displayItems == null || displayItems.Count == 0)
            {
                return fallbackSymbol?.Name ?? string.Empty;
            }

            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (DisplayItem displayItem in displayItems)
            {
                string symbolName = GetSymbolName(displayItem);
                if (string.IsNullOrWhiteSpace(symbolName))
                {
                    continue;
                }
                counts[symbolName] = counts.TryGetValue(symbolName, out int current) ? current + 1 : 1;
            }

            if (counts.Count == 0)
            {
                return fallbackSymbol?.Name ?? string.Empty;
            }

            if (counts.Count == 1)
            {
                return counts.Keys.First();
            }

            string superScatter = counts.Keys.FirstOrDefault(name => name.IndexOf("SuperScatter", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrEmpty(superScatter))
            {
                return superScatter;
            }

            return counts.OrderByDescending(kvp => kvp.Value).ThenBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase).First().Key;
        }

        private static string GetSymbolName(DisplayItem displayItem)
        {
            SymbolConfig symbol = GetSymbolConfig(displayItem);
            return symbol?.Name ?? string.Empty;
        }

        private static SymbolConfig GetSymbolConfig(DisplayItem displayItem)
        {
            if (displayItem == null)
            {
                return null;
            }

            SymbolConfig symbol = GetSymbolFromProperty(displayItem, DisplayItemSymbolProperty);
            if (symbol != null)
            {
                return symbol;
            }

            symbol = GetSymbolFromField(displayItem, DisplayItemSymbolField);
            if (symbol != null)
            {
                return symbol;
            }

            symbol = GetSymbolFromProperty(displayItem, DisplayItemBaseSymbolProperty);
            if (symbol != null)
            {
                return symbol;
            }

            return GetSymbolFromField(displayItem, DisplayItemBaseSymbolField);
        }

        private static SymbolConfig GetSymbolFromProperty(DisplayItem displayItem, PropertyInfo property)
        {
            if (property == null)
            {
                return null;
            }

            try
            {
                return property.GetValue(displayItem) as SymbolConfig;
            }
            catch
            {
                return null;
            }
        }

        private static SymbolConfig GetSymbolFromField(DisplayItem displayItem, FieldInfo field)
        {
            if (field == null)
            {
                return null;
            }

            try
            {
                return field.GetValue(displayItem) as SymbolConfig;
            }
            catch
            {
                return null;
            }
        }
    }
}