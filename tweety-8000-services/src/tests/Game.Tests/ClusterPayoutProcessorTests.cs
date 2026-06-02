using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;

/// <summary>
/// Integration-style tests for <see cref="ClusterPayoutProcessor"/> wired through real-ish
/// <see cref="PayoutProcessorConfig"/> / <see cref="Display"/> objects.
/// </summary>
/// <remarks>
/// Cluster payout product scenarios (cross-reference for coverage):
/// <list type="number">
/// <item><description>Pay-anywhere: wins from total matching symbol count on the grid, not paylines.</description></item>
/// <item><description>Base bet: payouts use pay-table multipliers (here <see cref="PayoutType.TotalBet"/>); actual × base bet is typically applied outside this matcher.</description></item>
/// <item><description>Thresholds: below minimum → no pay; at threshold → pay; above → correct tier.</description></item>
/// <item><description>Best tier only per symbol (no stacking lower tiers).</description></item>
/// <item><description>Multiple qualifying symbols → separate payout results.</description></item>
/// </list>
/// <see cref="ClusterMatcherTests"/> exercises the low-level <see cref="ClusterMatcher"/> in more depth.
/// </remarks>
public class ClusterPayoutProcessorTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // ────────────────────────────────────────────────────
    //  IPayoutProcessor — wiring and identity (not scenario-specific)
    // ────────────────────────────────────────────────────

    /// <summary>Guarantees the processor can be used wherever <see cref="IPayoutProcessor"/> is required.</summary>
    [Fact]
    public void ImplementsIPayoutProcessor()
    {
        Assert.True(typeof(IPayoutProcessor).IsAssignableFrom(typeof(ClusterPayoutProcessor)));
    }

    /// <summary>Config name surfaces correctly for logging/diagnostics and processor selection.</summary>
    [Fact]
    public void Name_ReturnsConfigName()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("MyProcessor", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);

        Assert.Equal("MyProcessor", processor.Name);
    }

    // ────────────────────────────────────────────────────
    //  Cluster wins via MatchWins — Scenarios 1 (pay-anywhere count), 3 (threshold met)
    // ────────────────────────────────────────────────────

    /// <summary>
    /// Scenario 1 + 3: Full grid of one symbol meets cluster threshold; result is cluster type with configured pay amount.
    /// Validates end-to-end path: config → processor → <see cref="ClusterMatcher"/>-style outcome.
    /// </summary>
    [Fact]
    public void MatchWins_IncludesClusterResults_WhenClusterGroupExists()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        Display display = CreateDisplay(3, 3, FilledSymbols(9, high1, symbols));

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Contains(results, r => r.Type == WinResultType.Cluster && r.Amount == 20m);
    }

    /// <summary>Scenario 3 (negative): Symbol count below minimum threshold yields no wins through the processor.</summary>
    [Fact]
    public void MatchWins_ReturnsEmpty_WhenNoWinsAtAll()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        // Only 3 High1 on 3x3 → no cluster win
        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "High1"), 3)
            .Concat(Enumerable.Repeat(Resolve(symbols, "Low1"), 6)).ToArray();
        Display display = CreateDisplay(3, 3, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Empty(results);
    }

    /// <summary>
    /// Scenario 5 (related): When both cluster and scatter groups qualify, both win types appear as separate results.
    /// Ensures the processor does not drop non-cluster groups that share the pay table.
    /// </summary>
    [Fact]
    public void MatchWins_CombinesScatterAndClusterResults()
    {
        // Both Scatter and Cluster groups in one pay table
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData scatter = CreateSymbolData(2, "Scatter", "Scatter");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, scatter);

        PayTableGroupConfigData clusterGroup = BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
            BuildEntry(0, "High1", 3, 5m));
        PayTableGroupConfigData scatterGroup = BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
            BuildEntry(1, "Scatter", 3, 10m));

        PayoutProcessorConfig config = BuildProcessorConfigWithGroups("Test", symbols,
            new[] { 0, 1, 2, 3, 4, 5 },
            clusterGroup, scatterGroup);

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);

        // 3 High1 + 3 Scatter on 3x2
        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "High1"), 3)
            .Concat(Enumerable.Repeat(Resolve(symbols, "Scatter"), 3)).ToArray();
        Display display = CreateDisplay(3, 2, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Contains(results, r => r.Type == WinResultType.Cluster);
        Assert.Contains(results, r => r.Type == 2); // WinResultType.Scatter
    }

    /// <summary>
    /// FreeSpins path: pay-table Scatter cash must not apply; cluster wins must still evaluate.
    /// </summary>
    [Fact]
    public void MatchWins_WhenSuppressPaytableScatter_OmitsScatter_KeepsCluster()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData scatter = CreateSymbolData(2, "Scatter", "Scatter");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, scatter);

        PayTableGroupConfigData clusterGroup = BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
            BuildEntry(0, "High1", 3, 5m));
        PayTableGroupConfigData scatterGroup = BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
            BuildEntry(1, "Scatter", 3, 10m));

        PayoutProcessorConfig config = BuildProcessorConfigWithGroups("Test", symbols,
            new[] { 0, 1, 2, 3, 4, 5 },
            clusterGroup, scatterGroup);

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config, suppressPaytableScatter: true);

        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "High1"), 3)
            .Concat(Enumerable.Repeat(Resolve(symbols, "Scatter"), 3)).ToArray();
        Display display = CreateDisplay(3, 2, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Contains(results, r => r.Type == WinResultType.Cluster);
        Assert.DoesNotContain(results, r => r.Type == WinResultType.Scatter);
    }

    // ────────────────────────────────────────────────────
    //  Tiered cluster payout via processor — Scenarios 3 (tier at count) + 4 (best tier only)
    // ────────────────────────────────────────────────────

    /// <summary>
    /// Edge case: entire visible grid (e.g. 5×6) one symbol through real processor wiring — same outcome as matcher stress test.
    /// </summary>
    [Fact]
    public void MatchWins_FullGrid5By6_SingleSymbol_ThroughProcessor()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        const int columns = 5;
        const int rows = 6;
        Display display = CreateDisplay(columns, rows, FilledSymbols(columns * rows, high1, symbols));

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Contains(results, r => r.Type == WinResultType.Cluster && r.Amount == 100m && r.Indexes.Count == 30);
    }

    /// <summary>
    /// Scenario 3 + 4: Count falls between two tiers; payout and entry id must match the best qualifying tier only (single result).
    /// </summary>
    [Fact]
    public void MatchWins_AwardsBestTier_ViaProcessor()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData filler = CreateSymbolData(2, "Low1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, filler);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 12, 100m),
                BuildEntry(1, "High1", 10, 50m),
                BuildEntry(2, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);

        // 11 High1 + 1 filler on 4x3 → tier 10 → payout 50
        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "High1"), 11)
            .Concat(Enumerable.Repeat(Resolve(symbols, "Low1"), 1)).ToArray();
        Display display = CreateDisplay(4, 3, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.Single(results);
        Assert.Equal(50m, results[0].Amount);
        Assert.Equal(1, results[0].Id);
    }

    /// <summary>
    /// Through processor wiring: all-wild full screen must not create a cluster result for native symbol tiers.
    /// </summary>
    [Fact]
    public void MatchWins_AllWildsThroughProcessor_NoClusterResult()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolConfigData wild = CreateSymbolData(99, "Wild", "Wild");
        SymbolsConfig symbols = BuildSymbolsConfig(high1, wild);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "Wild"), 30).ToArray();
        Display display = CreateDisplay(5, 6, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.DoesNotContain(results, r => r.Type == WinResultType.Cluster);
    }

    /// <summary>
    /// Through processor wiring: two cluster groups can each award same symbol (documents unusual config behavior).
    /// </summary>
    [Fact]
    public void MatchWins_TwoClusterGroupsThroughProcessor_SameSymbolCanAwardTwice()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere, BuildEntry(0, "High1", 8, 20m)),
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere, BuildEntry(1, "High1", 8, 7m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        Display display = CreateDisplay(4, 3, FilledSymbols(12, high1, symbols));

        List<PayoutResult> results = processor.MatchWins(display);
        List<PayoutResult> clusterResults = results.Where(r => r.Type == WinResultType.Cluster).ToList();

        Assert.Equal(2, clusterResults.Count);
        Assert.Contains(clusterResults, r => r.Amount == 20m);
        Assert.Contains(clusterResults, r => r.Amount == 7m);
    }

    /// <summary>
    /// Processor config edge: zero-count cluster tiers are rejected by pay-table validation.
    /// </summary>
    [Fact]
    public void BuildProcessorConfig_Throws_WhenClusterEntryCountIsZero()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);

        Assert.Throws<Anvil.Core.Engine.Exceptions.AnvilConfigurationException>(() =>
            BuildProcessorConfig("Test", symbols,
                BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                    BuildEntry(0, "High1", 0, 9m))));
    }

    /// <summary>
    /// Pay table without cluster group should not produce cluster type results through processor.
    /// </summary>
    [Fact]
    public void MatchWins_NoClusterGroupThroughProcessor_NoClusterTypeResult()
    {
        SymbolConfigData scatter = CreateSymbolData(1, "Scatter", "Scatter");
        SymbolsConfig symbols = BuildSymbolsConfig(scatter);
        PayoutProcessorConfig config = BuildProcessorConfigWithGroups("Test", symbols,
            new[] { 0, 1, 2, 3, 4, 5 },
            BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
                BuildEntry(0, "Scatter", 3, 10m)));

        ClusterPayoutProcessor processor = new ClusterPayoutProcessor(config);
        SymbolConfig[] displaySyms = Enumerable.Repeat(Resolve(symbols, "Scatter"), 6).ToArray();
        Display display = CreateDisplay(3, 2, displaySyms);

        List<PayoutResult> results = processor.MatchWins(display);

        Assert.DoesNotContain(results, r => r.Type == WinResultType.Cluster);
    }

    // ────────────────────────────────────────────────────
    //  GameLogic.DeterminePayoutProcessor — factory wiring (regression guard)
    // ────────────────────────────────────────────────────

    /// <summary>
    /// Ensures game logic selects <see cref="ClusterPayoutProcessor"/> for cluster pay-table configs
    /// (prevents silent fallback to wrong processor after refactors).
    /// </summary>
    [Fact]
    public void GameLogic_DeterminePayoutProcessor_ReturnsClusterProcessor()
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        GameLogic logic = new GameLogic();

        IPayoutProcessor processor = logic.DeterminePayoutProcessor(null, null, config);

        Assert.IsType<ClusterPayoutProcessor>(processor);
    }

    /// <summary>Null processor config fails fast instead of producing undefined payout behavior.</summary>
    [Fact]
    public void GameLogic_DeterminePayoutProcessor_FallsBackForNullConfig()
    {
        GameLogic logic = new GameLogic();

        Assert.Throws<Anvil.Core.Engine.Exceptions.AnvilRuntimeException>(() =>
            logic.DeterminePayoutProcessor(null, null, null));
    }

    [Theory]
    [InlineData("FreeSpins", true)]
    [InlineData("freeSpins", true)]
    [InlineData("SuperFreeSpins", true)]
    [InlineData("superfreespins", true)]
    [InlineData("BaseGame", false)]
    [InlineData("Bonus", false)]
    public void GameLogic_DeterminePayoutProcessor_SetsScatterSuppression_OnFreeSpinStages(string stageName, bool expectedSuppress)
    {
        SymbolConfigData high1 = CreateSymbolData(1, "High1");
        SymbolsConfig symbols = BuildSymbolsConfig(high1);
        PayoutProcessorConfig config = BuildProcessorConfig("Test", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m)));

        GameLogic logic = new GameLogic();
        GameState st = CreateGameStateWithStageName(stageName);
        IPayoutProcessor processor = logic.DeterminePayoutProcessor(null, st, config);

        ClusterPayoutProcessor clusterProcessor = Assert.IsType<ClusterPayoutProcessor>(processor);
        FieldInfo field = typeof(ClusterPayoutProcessor).GetField("_suppressPaytableScatter", InstanceFlags)
            ?? throw new InvalidOperationException("ClusterPayoutProcessor._suppressPaytableScatter field missing.");
        bool suppress = (bool)field.GetValue(clusterProcessor)!;
        Assert.Equal(expectedSuppress, suppress);
    }

    private static GameState CreateGameStateWithStageName(string stageName)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        GameStageConfig stage = (GameStageConfig)FormatterServices.GetUninitializedObject(typeof(GameStageConfig));
        typeof(GameStageConfig).GetField("<Name>k__BackingField", InstanceFlags)?.SetValue(stage, stageName);

        FieldInfo stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!;
        object stages = FormatterServices.GetUninitializedObject(stagesField.FieldType);
        stagesField.FieldType.GetProperty("Current", InstanceFlags)?.SetValue(stages, stage);
        stagesField.SetValue(state, stages);
        return state;
    }

    // ════════════════════════════════════════════════════
    //  Helpers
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

    private static SymbolConfig Resolve(SymbolsConfig symbols, string name)
    {
        return symbols.Get(name);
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
        return new PayTableConfig(new PayTableConfigData { Name = name, Groups = groups }, symbols);
    }

    private static PayoutProcessorConfig BuildProcessorConfig(string name, SymbolsConfig symbols, params PayTableGroupConfigData[] groups)
    {
        PayTableConfig payTable = BuildPayTable(name, symbols, groups);

        PayTablesConfig tables = (PayTablesConfig)FormatterServices.GetUninitializedObject(typeof(PayTablesConfig));
        SetupTablesConfig(tables, name, payTable);

        PayoutProcessorConfigData data = new PayoutProcessorConfigData
        {
            Name = name,
            PayTable = name,
            Lines = null,
            WaysIndexes = null,
            ScatterIndexes = null,
            LineFlags = Array.Empty<string>(),
            WaysFlags = Array.Empty<string>(),
            ScatterFlags = Array.Empty<string>(),
            Flags = Array.Empty<string>()
        };

        return new PayoutProcessorConfig(data, tables);
    }

    private static PayoutProcessorConfig BuildProcessorConfigWithGroups(
        string name, SymbolsConfig symbols, int[] scatterIndexes,
        params PayTableGroupConfigData[] groups)
    {
        PayTableConfig payTable = BuildPayTable(name, symbols, groups);

        PayTablesConfig tables = (PayTablesConfig)FormatterServices.GetUninitializedObject(typeof(PayTablesConfig));
        SetupTablesConfig(tables, name, payTable);

        PayoutProcessorConfigData data = new PayoutProcessorConfigData
        {
            Name = name,
            PayTable = name,
            Lines = null,
            WaysIndexes = null,
            ScatterIndexes = scatterIndexes,
            LineFlags = Array.Empty<string>(),
            WaysFlags = Array.Empty<string>(),
            ScatterFlags = Array.Empty<string>(),
            Flags = Array.Empty<string>()
        };

        return new PayoutProcessorConfig(data, tables);
    }

    private static void SetupTablesConfig(PayTablesConfig tables, string name, PayTableConfig payTable)
    {
        // PayTablesConfig inherits AnvilConfigurationBase<string, PayTableConfig>.
        // We need to set its internal data structure via reflection.
        Type? baseType = typeof(PayTablesConfig);
        while (baseType != null && baseType.Name != "AnvilConfigurationBase`2")
            baseType = baseType.BaseType;

        if (baseType != null)
        {
            FieldInfo? itemsField = baseType.GetField("_items", InstanceFlags);
            FieldInfo? lookupField = baseType.GetField("_lookup", InstanceFlags);

            if (itemsField != null)
                itemsField.SetValue(tables, new PayTableConfig[] { payTable });
            if (lookupField != null)
            {
                Dictionary<string, PayTableConfig> lookup = new Dictionary<string, PayTableConfig>
                {
                    { name, payTable }
                };
                lookupField.SetValue(tables, lookup);
            }
        }

        FieldInfo? entriesField = typeof(PayTablesConfig).GetField("_entries", InstanceFlags);
        if (entriesField != null)
        {
            Dictionary<int, PayTableEntryConfig> entries = new Dictionary<int, PayTableEntryConfig>();
            for (int g = 0; g < payTable.Count; g++)
            {
                PayTableGroupConfig group = payTable[g];
                for (int e = 0; e < group.Count; e++)
                {
                    PayTableEntryConfig entry = group[e];
                    entries[entry.Id] = entry;
                }
            }
            entriesField.SetValue(tables, entries);
        }
    }

    private static SymbolConfig[] FilledSymbols(int count, SymbolConfigData symbolData, SymbolsConfig symbols)
    {
        SymbolConfig sym = symbols.Get(symbolData.Name);
        return Enumerable.Repeat(sym, count).ToArray();
    }

    private static Display CreateDisplay(int columns, int rows, SymbolConfig[] resolvedSymbols)
    {
        return (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { columns, rows, (IList<SymbolConfig>)resolvedSymbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;
    }

    private static void SetField(object target, string fieldName, object? value)
    {
        target.GetType().GetField(fieldName, InstanceFlags)!.SetValue(target, value);
    }
}
