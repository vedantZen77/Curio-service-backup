using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.GameLogic;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;

/// <summary>
/// Unit tests for <see cref="ClusterMatcher.MatchWins"/> — pure cluster evaluation against a <see cref="PayTableConfig"/>.
/// </summary>
/// <remarks>
/// Cluster payout product scenarios (what these tests help prove):
/// <list type="number">
/// <item><description>Pay-anywhere: counts are global on the grid; results use non-payline fields (e.g. Payline -1).</description></item>
/// <item><description>Base bet: entries use table payout amounts with <see cref="PayoutType.TotalBet"/>; multiplying by stake is outside this class.</description></item>
/// <item><description>Thresholds: below min → no pay; at threshold → pay; between tiers → correct tier.</description></item>
/// <item><description>Best tier only: multiple rows for same symbol still yield one result at the highest qualifying tier.</description></item>
/// <item><description>Independent symbols: two symbols both qualifying produce two <see cref="PayoutResult"/> entries.</description></item>
/// </list>
/// </remarks>
public class ClusterMatcherTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // ────────────────────────────────────────────────────
    //  Basic matching — guards + Scenario 3 (threshold boundaries)
    // ────────────────────────────────────────────────────

    /// <summary>Null pay table must not throw; yields no wins (safe no-op for callers).</summary>
    [Fact]
    public void MatchWins_ReturnsEmpty_WhenTableIsNull()
    {
        Display display = CreateDisplay(3, 3, FilledSymbols(9, CreateSymbolData(1, "High1")));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, null);

        Assert.Empty(results);
    }

    /// <summary>Without a Cluster group, <see cref="ClusterMatcher"/> returns nothing (scatter-only tables are ignored here).</summary>
    [Fact]
    public void MatchWins_ReturnsEmpty_WhenNoClusterGroupExists()
    {
        // Pay table with only a Scatter group, no Cluster group
        SymbolConfigData scatterSym = CreateSymbolData(1, "Scatter", "Scatter");
        SymbolsConfig symbols = BuildSymbolsConfig(scatterSym);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
                BuildEntry(0, "Scatter", 3, 10m)));

        Display display = CreateDisplay(3, 3, FilledSymbols(9, scatterSym));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>Scenario 3: count = threshold−1 → no payout (boundary below minimum).</summary>
    [Fact]
    public void MatchWins_ReturnsEmpty_WhenSymbolCountBelowMinimumThreshold()
    {
        // Cluster requires 8, but only 7 on display
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        // 7 High1 + 2 filler = 9 total (3x3)
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 7)
            .Concat(Enumerable.Repeat(filler, 2)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>
    /// Scenario 1 + 3: Exact threshold count pays; metadata reflects cluster semantics (indexes size, Payline -1, Collapse).
    /// </summary>
    [Fact]
    public void MatchWins_AwardsPayout_WhenExactCountMeetsThreshold()
    {
        // Exactly 8 of High1 on a 3x3 grid (8 High1 + 1 filler)
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 8)
            .Concat(Enumerable.Repeat(filler, 1)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        PayoutResult result = results[0];
        Assert.Equal(20m, result.Amount);
        Assert.Equal(WinResultType.Cluster, result.Type);
        Assert.Equal(8, result.Indexes.Count);
        Assert.Equal(1, result.Ways);
        Assert.Equal(-1, result.Payline);
        Assert.True(result.Collapse);
    }

    /// <summary>Scenario 3: count &gt; minimum still pays base tier amount; indexes include every matching cell.</summary>
    [Fact]
    public void MatchWins_AwardsPayout_WhenCountExceedsThreshold()
    {
        // 9 of High1 on 3x3 (all cells), threshold is 8
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
        Assert.Equal(9, results[0].Indexes.Count);
    }

    // ────────────────────────────────────────────────────
    //  Tiered payout — Scenarios 3 (tier selection) + 4 (single best tier)
    // ────────────────────────────────────────────────────

    /// <summary>Scenario 3 + 4: Count between two non-min tiers selects the higher count tier, not the lower.</summary>
    [Fact]
    public void MatchWins_AwardsBestTier_WhenMultipleTiersConfigured()
    {
        // 3 tiers: 12→100, 10→50, 8→20. Display has 11 symbols → should award Count 10 tier (50)
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        // 11 High1 + 1 filler on a 4x3 grid
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 11)
            .Concat(Enumerable.Repeat(filler, 1)).ToArray();
        Display display = CreateDisplay(4, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(50m, results[0].Amount);
        Assert.Equal(1, results[0].Id);
        Assert.Equal(11, results[0].Indexes.Count);
    }

    /// <summary>Scenario 3 + 4: Enough symbols for top tier pays top amount and top entry id.</summary>
    [Fact]
    public void MatchWins_AwardsHighestTier_When12PlusSymbols()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        // 15 High1 on 5x3
        Display display = CreateDisplay(5, 3, FilledSymbols(15, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(100m, results[0].Amount);
        Assert.Equal(0, results[0].Id);
    }

    /// <summary>Scenario 3: Minimum tier only (count exactly at lowest configured tier).</summary>
    [Fact]
    public void MatchWins_AwardsLowestTier_WhenCountIs8()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        // 8 High1 + 4 filler on 4x3
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 8)
            .Concat(Enumerable.Repeat(filler, 4)).ToArray();
        Display display = CreateDisplay(4, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
        Assert.Equal(2, results[0].Id);
    }

    /// <summary>Scenario 3: With only high tiers configured, count below lowest tier threshold pays nothing.</summary>
    [Fact]
    public void MatchWins_AwardsNoPayout_WhenCountIs7_BelowLowestTier()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        // 7 High1 + 5 filler on 4x3
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 7)
            .Concat(Enumerable.Repeat(filler, 5)).ToArray();
        Display display = CreateDisplay(4, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    // ────────────────────────────────────────────────────
    //  Multiple symbols — Scenario 5 (independent payout entries per symbol)
    // ────────────────────────────────────────────────────

    /// <summary>Scenario 5: Two different symbols each meet threshold → two results with correct amounts/counts.</summary>
    [Fact]
    public void MatchWins_AwardsMultipleSymbols_Independently()
    {
        // Both High1 and High2 meet their thresholds
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High2", 8, 5m)));

        // 8 High1 + 8 High2 on a 4x4 grid
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 8)
            .Concat(Enumerable.Repeat(high2, 8)).ToArray();
        Display display = CreateDisplay(4, 4, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Equal(2, results.Count);
        Assert.Contains(results, r => r.Amount == 20m && r.Indexes.Count == 8);
        Assert.Contains(results, r => r.Amount == 5m && r.Indexes.Count == 8);
    }

    /// <summary>Scenario 5 (partial): Only symbols meeting threshold contribute results; others are omitted.</summary>
    [Fact]
    public void MatchWins_AwardsOnlyQualifyingSymbol_WhenOtherIsBelowThreshold()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High2", 8, 5m)));

        // 10 High1 (qualifies) + 5 High2 (does not qualify) on 5x3
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 10)
            .Concat(Enumerable.Repeat(high2, 5)).ToArray();
        Display display = CreateDisplay(5, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
    }

    /// <summary>Scenario 4 + 5: Each symbol gets its own best tier simultaneously (no cross-symbol interference).</summary>
    [Fact]
    public void MatchWins_AwardsCorrectTierPerSymbol_WhenDifferentCounts()
    {
        // High1: 12 on display → should get 12-tier (100)
        // High2: 9 on display → should get 8-tier (5)
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m),
                BuildEntry(3, "High2", 12, 50m),
                BuildEntry(4, "High2", 10, 20m),
                BuildEntry(5, "High2", 8, 5m)));

        // 12 High1 + 9 High2 on 7x3
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 12)
            .Concat(Enumerable.Repeat(high2, 9)).ToArray();
        Display display = CreateDisplay(7, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Equal(2, results.Count);
        PayoutResult h1Result = results.First(r => r.Id == 0);
        PayoutResult h2Result = results.First(r => r.Id == 5);
        Assert.Equal(100m, h1Result.Amount);
        Assert.Equal(12, h1Result.Indexes.Count);
        Assert.Equal(5m, h2Result.Amount);
        Assert.Equal(9, h2Result.Indexes.Count);
    }

    // ────────────────────────────────────────────────────
    //  One payout per symbol — Scenario 4 (no double-pay across tiers)
    // ────────────────────────────────────────────────────

    /// <summary>Scenario 4: Many tiers matched by one large count still produce exactly one payout (highest tier only).</summary>
    [Fact]
    public void MatchWins_AwardsOnlyOncePerSymbol_EvenIfMultipleEntriesMatch()
    {
        // High1 has 15 → meets Count 12 AND Count 10 AND Count 8
        // But should only award the highest (Count 12)
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        Display display = CreateDisplay(5, 3, FilledSymbols(15, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(100m, results[0].Amount);
    }

    // ────────────────────────────────────────────────────
    //  Wild symbol handling — engine rule (wilds excluded from cluster count)
    // ────────────────────────────────────────────────────

    /// <summary>Wild cells do not increase native symbol count; threshold not met when wilds pad the grid.</summary>
    [Fact]
    public void MatchWins_DoesNotCountWildSymbols_InClusterCount()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData wild = CreateSymbolData(99, "Wild", "Wild");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, wild);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        // 6 High1 + 3 Wild = 9 total, but only 6 count for cluster
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 6)
            .Concat(Enumerable.Repeat(wild, 3)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>Wild excluded from count but does not block paying cells when enough natives are present.</summary>
    [Fact]
    public void MatchWins_WildDoesNotCount_ButNativeSymbolStillQualifies()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData wild = CreateSymbolData(99, "Wild", "Wild");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, wild);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        // 8 High1 + 1 Wild = 9 total; 8 count for cluster → qualifies
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 8)
            .Concat(Enumerable.Repeat(wild, 1)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
        Assert.Equal(8, results[0].Indexes.Count);
    }

    // ────────────────────────────────────────────────────
    //  Invalid / empty display handling — robustness (affects effective Scenario 3 counts)
    // ────────────────────────────────────────────────────

    /// <summary>Inactive/invalid symbols are skipped so they cannot accidentally inflate or satisfy cluster counts.</summary>
    [Fact]
    public void MatchWins_SkipsInvalidSymbols_OnDisplay()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        // 7 High1 + 2 Inactive on 3x3 → only 7 valid → no payout
        SymbolConfig resolved = symbols.Get("High1");
        IList<SymbolConfig> displaySymbols = Enumerable.Repeat(resolved, 7)
            .Concat(Enumerable.Repeat(SymbolConfig.Inactive, 2)).ToList();

        Display display = (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { 3, 3, displaySymbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    // ────────────────────────────────────────────────────
    //  Collapse flag — cascade / removal behavior wiring from pay table
    // ────────────────────────────────────────────────────

    /// <summary>Pay-table <c>Collapse</c> true propagates to <see cref="PayoutResult.Collapse"/> for downstream features.</summary>
    [Fact]
    public void MatchWins_RespectsCollapseFlag_FromPayTableEntry()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntryWithCollapse(0, "High1", 8, 20m, true)));

        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.True(results[0].Collapse);
    }

    /// <summary>When entry disables collapse, result reflects false (non-removing wins).</summary>
    [Fact]
    public void MatchWins_NoCollapse_WhenEntryHasCollapseFalse()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntryWithCollapse(0, "High1", 8, 20m, false)));

        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.False(results[0].Collapse);
    }

    // ────────────────────────────────────────────────────
    //  Indexes correctness — Scenario 1 (positions anywhere on grid)
    // ────────────────────────────────────────────────────

    /// <summary>Scenario 1: Matching cells anywhere map to correct linear indexes (not line-based adjacency).</summary>
    [Fact]
    public void MatchWins_ReturnsCorrectIndexes_ForMatchingSymbols()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 3, 1m)));

        // 3x2 grid: [H, F, H, F, H, F] → High1 at indexes 0,2,4
        SymbolConfigData[] displaySyms = new[] { high1, filler, high1, filler, high1, filler };
        Display display = CreateDisplay(3, 2, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(new List<int> { 0, 2, 4 }, results[0].Indexes);
    }

    // ────────────────────────────────────────────────────
    //  PayoutResult fields — Scenario 1 + 2 (amount/id/type from pay table)
    // ────────────────────────────────────────────────────

    /// <summary>
    /// Scenario 1: Cluster metadata (no payline, Ways sentinel). Scenario 2: Amount matches pay-table entry (TotalBet type in config).
    /// </summary>
    [Fact]
    public void MatchWins_SetsPayoutResultFieldsCorrectly()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(42, "High1", 8, 99.5m)));

        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        PayoutResult r = results[0];
        Assert.Equal(42, r.Id);
        Assert.Equal(WinResultType.Cluster, r.Type);
        Assert.Equal(99.5m, r.Amount);
        Assert.Equal(1, r.Ways);
        Assert.Equal(-1, r.Payline);
        Assert.Equal(string.Empty, r.PaylineDefinition);
        Assert.Equal(1, r.Multiplier);
        Assert.Equal(0, r.Wilds);
    }

    // ────────────────────────────────────────────────────
    //  Large display (realistic 7x7 grid) — Scenarios 3–5 at production-like scale
    // ────────────────────────────────────────────────────

    /// <summary>Regression: larger grid with three symbols exercises tiers and independent results together.</summary>
    [Fact]
    public void MatchWins_WorksCorrectly_OnLargeGrid()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolConfigData low1 = CreateSymbolData(3, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2, low1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m),
                BuildEntry(3, "High2", 12, 50m),
                BuildEntry(4, "High2", 10, 20m),
                BuildEntry(5, "High2", 8, 5m),
                BuildEntry(6, "Low1", 12, 10m),
                BuildEntry(7, "Low1", 10, 2m),
                BuildEntry(8, "Low1", 8, 1m)));

        // 7x7 = 49 positions: 13 High1, 10 High2, 26 Low1
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 13)
            .Concat(Enumerable.Repeat(high2, 10))
            .Concat(Enumerable.Repeat(low1, 26)).ToArray();
        Display display = CreateDisplay(7, 7, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.Amount == 100m && r.Indexes.Count == 13);
        Assert.Contains(results, r => r.Amount == 20m && r.Indexes.Count == 10);
        Assert.Contains(results, r => r.Amount == 10m && r.Indexes.Count == 26);
    }

    // ────────────────────────────────────────────────────
    //  Mixed group types (Cluster + Scatter in same table) — isolation from Scenario 5 noise
    // ────────────────────────────────────────────────────

    /// <summary>ClusterMatcher only emits cluster wins; scatter group in same table does not duplicate as cluster.</summary>
    [Fact]
    public void MatchWins_OnlyProcessesClusterGroup_IgnoresScatterGroup()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData scatter = CreateSymbolData(2, "Scatter", "Scatter");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, scatter);

        PayTableGroupConfigData clusterGroup = BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
            BuildEntry(0, "High1", 8, 20m));
        PayTableGroupConfigData scatterGroup = BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
            BuildEntry(1, "Scatter", 3, 10m));

        PayTableConfig table = BuildPayTable("Test", symbols, clusterGroup, scatterGroup);

        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
        Assert.Equal(WinResultType.Cluster, results[0].Type);
    }

    // ────────────────────────────────────────────────────
    //  Edge: all different symbols, none reaching threshold — Scenario 3 (all below)
    // ────────────────────────────────────────────────────

    /// <summary>Scenario 3: Diverse grid where no single symbol reaches threshold → empty result set.</summary>
    [Fact]
    public void MatchWins_ReturnsEmpty_WhenAllSymbolsBelowThreshold()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolConfigData high3 = CreateSymbolData(3, "High3");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2, high3);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High2", 8, 5m),
                BuildEntry(2, "High3", 8, 4m)));

        // 3 each on 3x3 → none reach 8
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 3)
            .Concat(Enumerable.Repeat(high2, 3))
            .Concat(Enumerable.Repeat(high3, 3)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    // ────────────────────────────────────────────────────
    //  Edge cases — full grids, extreme layouts, degenerate configs
    // (product “what if every cell is the same symbol?”, wild-only screens, etc.)
    // ────────────────────────────────────────────────────

    /// <summary>
    /// Full slot grid (e.g. 5×6) of one paying symbol: count must equal cell count, top tier only, every board index listed once.
    /// </summary>
    [Fact]
    public void MatchWins_FullGrid5By6_SingleSymbol_AwardsHighestTierAndIndexesCoverAllCells()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        const int columns = 5;
        const int rows = 6;
        int cellCount = columns * rows;
        Display display = CreateDisplay(columns, rows, FilledSymbols(cellCount, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        PayoutResult r = results[0];
        Assert.Equal(100m, r.Amount);
        Assert.Equal(0, r.Id);
        Assert.Equal(cellCount, r.Indexes.Count);
        Assert.Equal(new HashSet<int>(Enumerable.Range(0, cellCount)), new HashSet<int>(r.Indexes));
    }

    /// <summary>
    /// Single horizontal strip: cluster is still “count anywhere”; row-major indexing must still find enough natives.
    /// </summary>
    [Fact]
    public void MatchWins_SingleRowWideGrid_AllSameSymbol_PaysWhenThresholdMet()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        Display display = CreateDisplay(12, 1, FilledSymbols(12, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(12, results[0].Indexes.Count);
        Assert.Equal(20m, results[0].Amount);
    }

    /// <summary>
    /// Single vertical strip (1 column × many rows): same as wide row — geometry must not matter for pay-anywhere counts.
    /// </summary>
    [Fact]
    public void MatchWins_SingleColumnTallGrid_AllSameSymbol_PaysWhenThresholdMet()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        Display display = CreateDisplay(1, 15, FilledSymbols(15, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(15, results[0].Indexes.Count);
    }

    /// <summary>
    /// Wilds are excluded from counts; an all-wild board must not produce a false cluster win for a native symbol entry.
    /// </summary>
    [Fact]
    public void MatchWins_AllWildsFullGrid_ReturnsEmpty()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData wild = CreateSymbolData(99, "Wild", "Wild");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, wild);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        Display display = CreateDisplay(5, 6, FilledSymbols(30, wild));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>
    /// Pay table lists cluster tiers for symbols that never appear: should not throw; on-grid symbol still evaluated normally.
    /// </summary>
    [Fact]
    public void MatchWins_ExtraPayTableSymbolsNotOnGrid_DoesNotBreakMatching()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData high2 = CreateSymbolData(2, "High2");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, high2);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High2", 8, 50m)));

        Display display = CreateDisplay(4, 3, FilledSymbols(12, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
    }

    /// <summary>
    /// No cluster row applies to symbols actually shown (wrong symbol ids in pay table vs reels) → empty, no crash.
    /// </summary>
    [Fact]
    public void MatchWins_NoClusterEntryForOnGridSymbols_ReturnsEmpty()
    {
        SymbolConfigData onGrid = CreateSymbolData(1, "OnlyOnGrid");
        SymbolConfigData inTableOnly = CreateSymbolData(2, "TableOnly");
        SymbolsConfig symbols = BuildSymbolsConfig(onGrid, inTableOnly);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "TableOnly", 8, 99m)));

        Display display = CreateDisplay(4, 3, FilledSymbols(12, onGrid));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>
    /// If the pay table defines two separate cluster groups, each group is evaluated independently (same symbol may match twice).
    /// Documents engine behavior for unusual configs — product usually keeps one cluster group.
    /// </summary>
    [Fact]
    public void MatchWins_TwoClusterGroups_EachCanAwardSameSymbol()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableGroupConfigData groupA = BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
            BuildEntry(0, "High1", 8, 20m));
        PayTableGroupConfigData groupB = BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
            BuildEntry(1, "High1", 8, 7m));
        PayTableConfig table = BuildPayTable("Test", symbols, groupA, groupB);

        Display display = CreateDisplay(4, 3, FilledSymbols(12, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.Equal(WinResultType.Cluster, r.Type));
        Assert.Contains(results, r => r.Amount == 20m);
        Assert.Contains(results, r => r.Amount == 7m);
    }

    /// <summary>
    /// Count far above top tier still pays top tier once (no overflow/extra tier requirement).
    /// </summary>
    [Fact]
    public void MatchWins_CountMuchLargerThanTopTier_StillSingleTopPayout()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        Display display = CreateDisplay(8, 5, FilledSymbols(40, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(100m, results[0].Amount);
        Assert.Equal(40, results[0].Indexes.Count);
    }

    /// <summary>
    /// Near-full grid: one filler drops count below a “full screen” top tier (here 30) so the next tier applies.
    /// </summary>
    [Fact]
    public void MatchWins_FullGridMinusOneCell_DropsToCorrectLowerTier()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 30, 100m),
                BuildEntry(1, "High1", 12, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        // 5×6 = 30 cells → 29 High1 + 1 filler (29 < top tier count 30)
        SymbolConfigData[] displaySyms = Enumerable.Repeat(high1, 29).Concat(Enumerable.Repeat(filler, 1)).ToArray();
        Display display = CreateDisplay(5, 6, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(50m, results[0].Amount);
        Assert.Equal(29, results[0].Indexes.Count);
    }

    /// <summary>
    /// Two symbols each occupy exactly half a 4×4 grid; both at threshold — independent results, correct counts.
    /// </summary>
    [Fact]
    public void MatchWins_CheckerboardSplitTwoSymbols_BothPayAtThreshold()
    {
        SymbolConfigData a = CreateSymbolData(1, "SymA");
        SymbolConfigData b = CreateSymbolData(2, "SymB");
        SymbolsConfig symbols = BuildSymbolsConfig(a, b);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "SymA", 8, 3m),
                BuildEntry(1, "SymB", 8, 5m)));

        // 4×4: 8×A then 8×B (not spatial checkerboard, but equal split edge)
        SymbolConfigData[] displaySyms = Enumerable.Repeat(a, 8).Concat(Enumerable.Repeat(b, 8)).ToArray();
        Display display = CreateDisplay(4, 4, displaySyms);

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Equal(2, results.Count);
        Assert.Contains(results, r => r.Amount == 3m && r.Indexes.Count == 8);
        Assert.Contains(results, r => r.Amount == 5m && r.Indexes.Count == 8);
    }

    /// <summary>
    /// Degenerate grid: zero cells should produce no payouts and no exceptions.
    /// </summary>
    [Fact]
    public void MatchWins_EmptyDisplay_ReturnsEmpty()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 1, 2m)));

        Display display = CreateDisplay(0, 0, Array.Empty<SymbolConfigData>());

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Empty(results);
    }

    /// <summary>
    /// Pay-table validation edge: zero count is invalid for symbol-based cluster entries.
    /// </summary>
    [Fact]
    public void BuildPayTable_Throws_WhenClusterEntryCountIsZero()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);

        Assert.Throws<Anvil.Core.Engine.Exceptions.AnvilConfigurationException>(() =>
            BuildPayTable("Test", symbols,
                BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                    BuildEntry(0, "High1", 0, 11m))));
    }

    /// <summary>
    /// Unsorted entries for the same symbol should still pick the highest payout tier due group sort mode.
    /// </summary>
    [Fact]
    public void MatchWins_UnsortedEntries_StillAwardsBestTier()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High1", 12, 100m),
                BuildEntry(2, "High1", 10, 50m)));

        Display display = CreateDisplay(5, 3, FilledSymbols(15, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(100m, results[0].Amount);
    }

    /// <summary>
    /// Pay-table validation edge: unknown symbol names are rejected during config construction.
    /// </summary>
    [Fact]
    public void BuildPayTable_Throws_WhenClusterEntrySymbolCannotResolve()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);

        Assert.Throws<Anvil.Core.Engine.Exceptions.AnvilConfigurationException>(() =>
            BuildPayTable("Test", symbols,
                BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                    BuildEntry(0, "NotInSymbolsConfig", 1, 999m),
                    BuildEntry(1, "High1", 8, 20m))));
    }

    /// <summary>
    /// Mix of native, wild, and inactive cells: only valid non-wild natives contribute to threshold checks.
    /// </summary>
    [Fact]
    public void MatchWins_MixedNativeWildInactive_CountsOnlyValidNativeSymbols()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData wild = CreateSymbolData(99, "Wild", "Wild");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, wild);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        SymbolConfig resolvedHigh = symbols.Get("High1");
        SymbolConfig resolvedWild = symbols.Get("Wild");
        IList<SymbolConfig> displaySymbols = Enumerable.Repeat(resolvedHigh, 8)
            .Concat(Enumerable.Repeat(resolvedWild, 3))
            .Concat(Enumerable.Repeat(SymbolConfig.Inactive, 1))
            .ToList();

        Display display = (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { 4, 3, displaySymbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(8, results[0].Indexes.Count);
    }

    /// <summary>
    /// Same symbol repeated as separate rows in one group must still pay once for that symbol.
    /// </summary>
    [Fact]
    public void MatchWins_DuplicateSymbolRowsInSameGroup_PaysOnlyOnce()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayTableConfig table = BuildPayTable("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m),
                BuildEntry(1, "High1", 8, 15m),
                BuildEntry(2, "High1", 8, 10m)));

        Display display = CreateDisplay(4, 3, FilledSymbols(12, high1));

        List<PayoutResult> results = ClusterMatcher.MatchWins(display, table);

        Assert.Single(results);
        Assert.Equal(20m, results[0].Amount);
    }

    // ════════════════════════════════════════════════════
    //  Helper methods — build real Anvil config objects
    // ════════════════════════════════════════════════════

    private static SymbolConfigData CreateSymbolData(int id, string name, params string[] flags)
    {
        return new SymbolConfigData
        {
            Id = id,
            Name = name,
            Flags = flags ?? Array.Empty<string>(),
            Density = 1,
            Multiplier = 0,
            MultiplierMode = SymbolMultiplierMode.NotConfigured,
            Substitutes = Array.Empty<string>(),
            Tags = Array.Empty<string>()
        };
    }

    private static SymbolsConfig BuildSymbolsConfig(params SymbolConfigData[] symbolDatas)
    {
        return new SymbolsConfig(symbolDatas);
    }

    private static PayTableEntryConfigData BuildEntry(int id, string symbol, int count, decimal payout)
    {
        return new PayTableEntryConfigData
        {
            Id = id,
            Symbol = symbol,
            Count = count,
            Payout = payout,
            PayoutType = PayoutType.TotalBet,
            MinNative = 0,
            Collapse = true,
            Effects = null,
            Name = null,
            Symbols = null
        };
    }

    private static PayTableEntryConfigData BuildEntryWithCollapse(int id, string symbol, int count, decimal payout, bool collapse)
    {
        PayTableEntryConfigData entry = BuildEntry(id, symbol, count, payout);
        entry.Collapse = collapse;
        return entry;
    }

    private static PayTableGroupConfigData BuildGroup(PayTableType type, PayTableDirection direction, params PayTableEntryConfigData[] entries)
    {
        return new PayTableGroupConfigData
        {
            PayoutType = PayoutType.TotalBet,
            Type = type,
            Direction = direction,
            Sort = PayTableSortMode.HighestPayout,
            Entries = entries
        };
    }

    private static PayTableConfig BuildPayTable(string name, SymbolsConfig symbols, params PayTableGroupConfigData[] groups)
    {
        PayTableConfigData data = new PayTableConfigData
        {
            Name = name,
            Groups = groups
        };
        return new PayTableConfig(data, symbols);
    }

    private static SymbolConfigData[] FilledSymbols(int count, SymbolConfigData symbol)
    {
        return Enumerable.Repeat(symbol, count).ToArray();
    }

    private static Display CreateDisplay(int columns, int rows, IList<SymbolConfigData> symbolDatas)
    {
        SymbolsConfig symbolsConfig = BuildSymbolsConfig(symbolDatas.Select(s => s).Distinct().ToArray());
        IList<SymbolConfig> resolvedSymbols = new List<SymbolConfig>();
        foreach (SymbolConfigData sd in symbolDatas)
        {
            SymbolConfig sym;
            if (sd.Id == -1)
            {
                resolvedSymbols.Add(SymbolConfig.Inactive);
            }
            else if (symbolsConfig.TryGet(sd.Name, out sym))
            {
                resolvedSymbols.Add(sym);
            }
            else
            {
                resolvedSymbols.Add(SymbolConfig.Inactive);
            }
        }

        return (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { columns, rows, resolvedSymbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;
    }

    private static Display CreateDisplay(int columns, int rows, SymbolConfigData[] symbolDatas)
    {
        return CreateDisplay(columns, rows, (IList<SymbolConfigData>)symbolDatas);
    }
}
