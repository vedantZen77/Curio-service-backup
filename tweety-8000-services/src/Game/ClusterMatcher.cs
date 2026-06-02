using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System.Collections.Generic;

namespace Anvil.GameLogic
{
    /// <summary>
    /// Evaluates cluster-based payouts: counts each symbol across the entire display
    /// and awards the best matching pay table entry per symbol type.
    /// </summary>
    public static class ClusterMatcher
    {
        public static List<PayoutResult> MatchWins(Display display, PayTableConfig table)
        {
            List<PayoutResult> results = new List<PayoutResult>();

            IReadOnlyList<PayTableGroupConfig> groups;
            if (table == null || !table.TryGetGroups(PayTableType.Cluster, out groups))
                return results;

            Dictionary<int, List<int>> symbolCounts = CountSymbols(display);

            for (int g = 0; g < groups.Count; g++)
            {
                ProcessClusterGroup(groups[g], symbolCounts, results);
            }

            return results;
        }

        private static Dictionary<int, List<int>> CountSymbols(Display display)
        {
            Dictionary<int, List<int>> counts = new Dictionary<int, List<int>>();

            for (int i = 0; i < display.Count; i++)
            {
                DisplayItem item = display[i];
                if (!item.HasValidSymbol || item.Symbol.IsWild)
                    continue;

                int symbolId = item.Symbol.Id;
                List<int> indexes;
                if (!counts.TryGetValue(symbolId, out indexes))
                {
                    indexes = new List<int>();
                    counts[symbolId] = indexes;
                }
                indexes.Add(item.Index);
            }

            return counts;
        }

        private static void ProcessClusterGroup(
            PayTableGroupConfig group,
            Dictionary<int, List<int>> symbolCounts,
            List<PayoutResult> results)
        {
            HashSet<int> awardedSymbols = new HashSet<int>();

            // Entries are sorted by HighestPayout (highest payout/count first).
            // First matching entry per symbol wins (best payout whose Count threshold is met).
            for (int e = 0; e < group.Count; e++)
            {
                PayTableEntryConfig entry = group[e];

                if (entry.Symbols == null || entry.Symbols.Count == 0)
                    continue;

                int symbolId = entry.Symbols[0].Id;

                if (awardedSymbols.Contains(symbolId))
                    continue;

                List<int> indexes;
                if (!symbolCounts.TryGetValue(symbolId, out indexes))
                    continue;

                // entry.Symbols.Count == the configured Count value (e.g. 12, 10, 8)
                if (indexes.Count >= entry.Symbols.Count)
                {
                    awardedSymbols.Add(symbolId);
                    results.Add(new PayoutResult(
                        entry,
                        WinResultType.Cluster,
                        1,
                        -1,
                        string.Empty,
                        1,
                        new List<int>(indexes),
                        0));
                }
            }
        }
    }
}
