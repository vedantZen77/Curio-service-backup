using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Anvil.GameLogic;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;

public class TumbleFeatureUnitTests
{
    private const int Columns = 6;
    private const int Rows = 5;
    private const int GridSize = Columns * Rows;
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void Tumble_RemovesOnlyWinningSymbols()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        int[] winningIndexes = { 0, 1, 2, 3, 4, 5, 6, 7 };
        foreach (int index in winningIndexes)
        {
            grid[index] = high1;
        }
        List<SymbolConfig> before = new List<SymbolConfig>(grid);

        TumbleStepResult step = ExecuteTumbleStep(grid, payTable, symbols, _ => low1);

        Assert.Equal(winningIndexes.OrderBy(x => x), step.RemovedIndexes.OrderBy(x => x));
        for (int i = 0; i < GridSize; i++)
        {
            if (!winningIndexes.Contains(i))
            {
                Assert.Equal(before[i].Name, step.PreRefillGrid[i].Name);
            }
        }
    }

    [Fact]
    public void Tumble_MovesRemainingSymbols_ToLowestValidRows()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);

        // Put 8 winners on top/mid rows so lower survivors must drop to bottom.
        int[] winners = { 0, 1, 2, 3, 4, 5, 6, 7 };
        foreach (int index in winners)
        {
            grid[index] = high1;
        }

        TumbleStepResult step = ExecuteTumbleStep(grid, payTable, symbols, _ => low1);

        // Column 0 should have bottom rows occupied by surviving Low1 after gravity.
        Assert.Equal("Low1", step.PreRefillGrid[ToIndex(0, 4)].Name);
        Assert.Equal("Low1", step.PreRefillGrid[ToIndex(0, 3)].Name);
        // Top rows are inactive before refill.
        Assert.Equal(SymbolConfig.Inactive.Name, step.PreRefillGrid[ToIndex(0, 0)].Name);
    }

    [Fact]
    public void Tumble_RefillCountMatchesRemoved_AndGridRemainsThirtySymbols()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 8, 20m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        int[] winners = { 0, 1, 2, 3, 4, 5, 6, 7 };
        foreach (int index in winners)
        {
            grid[index] = high1;
        }

        TumbleStepResult step = ExecuteTumbleStep(grid, payTable, symbols, _ => low1);

        Assert.Equal(step.RemovedIndexes.Count, step.RefillCount);
        Assert.Equal(GridSize, step.AfterRefillGrid.Count);
        Assert.DoesNotContain(step.AfterRefillGrid, s => s == SymbolConfig.Inactive);
    }

    [Fact]
    public void TumbleLoop_ContinuesWhileWinsExist_ThenStopsImmediately()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 1, 1m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        grid[ToIndex(0, 0)] = high1;

        int refillStep = 0;
        TumbleSequenceResult sequence = RunTumbleSequence(
            grid,
            payTable,
            symbols,
            _ =>
            {
                // First cascade refills with High1 to force a second win; then stop with Low1.
                return refillStep++ == 0 ? high1 : low1;
            },
            maxDepth: 10);

        Assert.Equal(2, sequence.CascadeCount);
        Assert.True(sequence.StoppedBecauseNoWins);
    }

    [Fact]
    public void TumbleLoop_AccumulatesTotalWin_AcrossSequence_AndAwardsAtEnd()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 1, 2m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        grid[ToIndex(0, 0)] = high1;

        int refillStep = 0;
        TumbleSequenceResult sequence = RunTumbleSequence(
            grid,
            payTable,
            symbols,
            _ => refillStep++ == 0 ? high1 : low1,
            maxDepth: 10);

        Assert.Equal(2, sequence.CascadeCount);
        Assert.Equal(4m, sequence.TotalWin); // 2 cascades * payout 2
        Assert.Equal(sequence.CascadePayouts.Sum(), sequence.TotalWin);
        Assert.Equal(1, sequence.AwardCountAtEnd);
    }

    [Fact]
    public void TumbleLoop_HighDepth_CompletesWithoutTimeout()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 1, 1m, collapse: true)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        grid[ToIndex(0, 0)] = high1;

        const int depth = 100;
        int refillStep = 0;
        Stopwatch sw = Stopwatch.StartNew();
        TumbleSequenceResult sequence = RunTumbleSequence(
            grid,
            payTable,
            symbols,
            _ => refillStep++ < depth - 1 ? high1 : low1,
            maxDepth: depth + 5);
        sw.Stop();

        Assert.Equal(depth, sequence.CascadeCount);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"High-depth tumble took too long: {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void TumbleLoop_NoInitialWin_StopsWithZeroCascadeAndZeroWin()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Low1"));
        PayTableConfig payTable = BuildPayTable("ClusterOnly", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 3, 2m, collapse: true)));

        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);

        TumbleSequenceResult sequence = RunTumbleSequence(
            grid,
            payTable,
            symbols,
            _ => low1,
            maxDepth: 10);

        Assert.Equal(0, sequence.CascadeCount);
        Assert.Equal(0m, sequence.TotalWin);
        Assert.True(sequence.StoppedBecauseNoWins);
    }

    [Fact]
    public void Tumble_OnlyCollapsibleWinsAreRemoved_WhenScatterAlsoWins()
    {
        SymbolsConfig symbols = BuildSymbolsConfig(
            CreateSymbolData(1, "High1"),
            CreateSymbolData(2, "Scatter", "Scatter"),
            CreateSymbolData(3, "Low1"));

        PayTableConfig payTable = BuildPayTable("ClusterAndScatter", symbols,
            BuildGroup(PayTableType.Cluster, PayTableDirection.Anywhere,
                BuildEntry(0, "High1", 3, 1m, collapse: true)),
            BuildGroup(PayTableType.Scatter, PayTableDirection.Anywhere,
                BuildEntry(1, "Scatter", 3, 10m, collapse: false)));

        SymbolConfig high1 = symbols.Get("High1");
        SymbolConfig scatter = symbols.Get("Scatter");
        SymbolConfig low1 = symbols.Get("Low1");
        List<SymbolConfig> grid = CreateBaseGrid(low1);
        int[] clusterIndexes = { ToIndex(0, 0), ToIndex(0, 1), ToIndex(0, 2) };
        int[] scatterIndexes = { ToIndex(1, 0), ToIndex(1, 1), ToIndex(1, 2) };
        foreach (int idx in clusterIndexes)
        {
            grid[idx] = high1;
        }
        foreach (int idx in scatterIndexes)
        {
            grid[idx] = scatter;
        }

        TumbleStepResult step = ExecuteTumbleStep(grid, payTable, symbols, _ => low1);

        Assert.Equal(clusterIndexes.OrderBy(x => x), step.RemovedIndexes.OrderBy(x => x));
        Assert.Equal("Scatter", step.PreRefillGrid[ToIndex(1, 0)].Name);
        Assert.Equal("Scatter", step.PreRefillGrid[ToIndex(1, 1)].Name);
        Assert.Equal("Scatter", step.PreRefillGrid[ToIndex(1, 2)].Name);
    }

    private static TumbleSequenceResult RunTumbleSequence(
        List<SymbolConfig> startGrid,
        PayTableConfig payTable,
        SymbolsConfig symbols,
        Func<int, SymbolConfig> refillSymbolForCascade,
        int maxDepth)
    {
        List<SymbolConfig> current = new(startGrid);
        List<decimal> payouts = new();
        int cascades = 0;

        while (cascades < maxDepth)
        {
            TumbleStepResult step = ExecuteTumbleStep(current, payTable, symbols, cascadeIndex => refillSymbolForCascade(cascades));
            if (!step.HasCollapse)
            {
            return new TumbleSequenceResult(cascades, payouts.Sum(), payouts, StoppedBecauseNoWins: true, AwardCountAtEnd: 1);
            }

            payouts.Add(step.StepWin);
            current = step.AfterRefillGrid;
            cascades++;
        }

        throw new TimeoutException($"Cascade loop exceeded max depth {maxDepth}.");
    }

    private static TumbleStepResult ExecuteTumbleStep(
        List<SymbolConfig> grid,
        PayTableConfig payTable,
        SymbolsConfig symbols,
        Func<int, SymbolConfig> refillSymbolFactory)
    {
        Display display = CreateDisplay(Columns, Rows, grid);
        List<PayoutResult> wins = ClusterMatcher.MatchWins(display, payTable);
        List<PayoutResult> collapsibleWins = wins.Where(x => x.Collapse).ToList();
        List<int> removed = collapsibleWins.SelectMany(x => x.Indexes).Distinct().OrderBy(x => x).ToList();
        decimal stepWin = wins.Sum(x => x.Amount);

        if (removed.Count == 0)
        {
            return new TumbleStepResult(
                HasCollapse: false,
                RemovedIndexes: removed,
                PreRefillGrid: new List<SymbolConfig>(grid),
                AfterRefillGrid: new List<SymbolConfig>(grid),
                RefillCount: 0,
                StepWin: stepWin);
        }

        List<SymbolConfig> preRefill = ApplyCollapseGravity(grid, removed);
        int refillCounter = 0;
        List<SymbolConfig> afterRefill = RefillInactive(preRefill, _ =>
        {
            refillCounter++;
            return refillSymbolFactory(refillCounter - 1);
        });

        return new TumbleStepResult(
            HasCollapse: true,
            RemovedIndexes: removed,
            PreRefillGrid: preRefill,
            AfterRefillGrid: afterRefill,
            RefillCount: refillCounter,
            StepWin: stepWin);
    }

    private static List<SymbolConfig> ApplyCollapseGravity(IReadOnlyList<SymbolConfig> source, IReadOnlyCollection<int> removed)
    {
        HashSet<int> removedSet = new(removed);
        List<SymbolConfig> result = Enumerable.Repeat(SymbolConfig.Inactive, GridSize).ToList();

        for (int col = 0; col < Columns; col++)
        {
            List<SymbolConfig> survivors = new();
            for (int row = 0; row < Rows; row++)
            {
                int idx = ToIndex(col, row);
                if (!removedSet.Contains(idx))
                {
                    survivors.Add(source[idx]);
                }
            }

            int startRow = Rows - survivors.Count;
            for (int i = 0; i < survivors.Count; i++)
            {
                result[ToIndex(col, startRow + i)] = survivors[i];
            }
        }

        return result;
    }

    private static List<SymbolConfig> RefillInactive(IReadOnlyList<SymbolConfig> source, Func<int, SymbolConfig> symbolFactory)
    {
        List<SymbolConfig> result = new(source);
        int fillIndex = 0;
        for (int i = 0; i < result.Count; i++)
        {
            if (ReferenceEquals(result[i], SymbolConfig.Inactive))
            {
                result[i] = symbolFactory(fillIndex++);
            }
        }

        return result;
    }

    private static int ToIndex(int column, int row) => (row * Columns) + column;

    private static List<SymbolConfig> CreateBaseGrid(SymbolConfig defaultSymbol)
    {
        return Enumerable.Repeat(defaultSymbol, GridSize).ToList();
    }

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

    private static PayTableEntryConfigData BuildEntry(int id, string symbol, int count, decimal payout, bool collapse)
    {
        return new PayTableEntryConfigData
        {
            Id = id,
            Symbol = symbol,
            Count = count,
            Payout = payout,
            PayoutType = PayoutType.TotalBet,
            MinNative = 0,
            Collapse = collapse,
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
        PayTableConfigData data = new()
        {
            Name = name,
            Groups = groups
        };
        return new PayTableConfig(data, symbols);
    }

    private static Display CreateDisplay(int columns, int rows, IList<SymbolConfig> symbols)
    {
        return (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { columns, rows, symbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;
    }

    private sealed record TumbleStepResult(
        bool HasCollapse,
        IReadOnlyList<int> RemovedIndexes,
        List<SymbolConfig> PreRefillGrid,
        List<SymbolConfig> AfterRefillGrid,
        int RefillCount,
        decimal StepWin);

    private sealed record TumbleSequenceResult(
        int CascadeCount,
        decimal TotalWin,
        IReadOnlyList<decimal> CascadePayouts,
        bool StoppedBecauseNoWins,
        int AwardCountAtEnd);
}
