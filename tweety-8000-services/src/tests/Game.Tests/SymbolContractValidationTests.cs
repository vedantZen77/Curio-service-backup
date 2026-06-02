using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Game.Tests;

public class SymbolContractValidationTests
{
    [Fact]
    public void SymbolCatalog_HasExpectedCoreComposition_AndNoWildSymbol()
    {
        GameDataDocument data = LoadGameData();

        Assert.Equal(4, data.Symbols.Count(s => s.Name.StartsWith("High", StringComparison.Ordinal)));
        Assert.Equal(5, data.Symbols.Count(s => s.Name.StartsWith("Low", StringComparison.Ordinal)));
        Assert.Equal(1, data.Symbols.Count(s => s.Name.Equals("Scatter", StringComparison.Ordinal)));
        Assert.Equal(0, data.Symbols.Count(s => s.Name.IndexOf("Wild", StringComparison.OrdinalIgnoreCase) >= 0));

        Assert.Equal(data.Symbols.Count, data.Symbols.Select(s => s.Id).Distinct().Count());
        Assert.Equal(data.Symbols.Count, data.Symbols.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void SymbolCatalog_KeepsScatterAndMultiplierBombIdentitiesValid()
    {
        GameDataDocument data = LoadGameData();

        SymbolDefinition scatter = data.Symbols.Single(s => s.Name.Equals("Scatter", StringComparison.Ordinal));
        Assert.Contains("Scatter", scatter.Flags);

        IReadOnlyList<SymbolDefinition> multiplierFamily = data.Symbols
            .Where(s => s.Name.StartsWith("MultiplierBomb", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(multiplierFamily);
        Assert.Contains(multiplierFamily, s => s.Name.Equals("MultiplierBomb", StringComparison.Ordinal));
        Assert.Equal(multiplierFamily.Count, multiplierFamily.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void SymbolSets_ContainOnlyKnownSymbols_AndNeverContainWild()
    {
        GameDataDocument data = LoadGameData();
        HashSet<string> knownSymbols = data.Symbols.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);

        foreach (SymbolSetDefinition symbolSet in data.SymbolSets)
        {
            Assert.NotEmpty(symbolSet.Symbols);
            Assert.All(symbolSet.Symbols, symbolName =>
            {
                Assert.Contains(symbolName, knownSymbols);
                Assert.DoesNotContain("Wild", symbolName, StringComparison.OrdinalIgnoreCase);
            });
        }
    }

    [Fact]
    public void StageGating_RestrictsMultiplierBombSymbols_ToFreeSpinWeightedDisplays()
    {
        GameDataDocument data = LoadGameData();

        GameStageDefinition baseGame = data.GameStages.Single(x => x.Name.Equals("BaseGame", StringComparison.Ordinal));
        GameStageDefinition freeSpins = data.GameStages.Single(x => x.Name.Equals("FreeSpins", StringComparison.Ordinal));

        IReadOnlyList<string> baseWeightedDisplays = GetWeightedDisplays(baseGame);
        IReadOnlyList<string> freeSpinWeightedDisplays = GetWeightedDisplays(freeSpins);

        Assert.NotEmpty(baseWeightedDisplays);
        Assert.NotEmpty(freeSpinWeightedDisplays);

        foreach (string displayName in baseWeightedDisplays)
        {
            IReadOnlyList<string> symbols = ResolveDisplaySymbols(displayName, data);
            Assert.DoesNotContain(symbols, x => x.StartsWith("MultiplierBomb", StringComparison.Ordinal));
        }

        bool freeSpinsHasMultiplierBomb = freeSpinWeightedDisplays
            .Select(displayName => ResolveDisplaySymbols(displayName, data))
            .Any(symbols => symbols.Any(x => x.StartsWith("MultiplierBomb", StringComparison.Ordinal)));
        Assert.True(freeSpinsHasMultiplierBomb);
    }

    [Fact]
    public void SymbolValidationHelper_Throws_OnUnknownSymbolName()
    {
        HashSet<string> known = new(new[] { "High1", "Low1", "Scatter" }, StringComparer.Ordinal);
        List<string> generated = new() { "High1", "UnknownSymbol", "Low1" };

        Assert.Throws<InvalidOperationException>(() => AssertSymbolUniverse(generated, known));
    }

    private static IReadOnlyList<string> GetWeightedDisplays(GameStageDefinition stage)
    {
        List<string> displays = new();
        for (int i = 0; i < stage.Displays.Count && i < stage.DisplayWeights.Count; i++)
        {
            if (stage.DisplayWeights[i] > 0)
            {
                displays.Add(stage.Displays[i]);
            }
        }

        return displays;
    }

    private static IReadOnlyList<string> ResolveDisplaySymbols(string displayName, GameDataDocument data)
    {
        DisplayDefinition display = data.Displays.Single(x => x.Name.Equals(displayName, StringComparison.Ordinal));
        return display.SymbolSets
            .SelectMany(setName => data.SymbolSets.Single(x => x.Name.Equals(setName, StringComparison.Ordinal)).Symbols)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static void AssertSymbolUniverse(IEnumerable<string> symbols, IReadOnlySet<string> knownSymbols)
    {
        foreach (string symbol in symbols)
        {
            if (!knownSymbols.Contains(symbol))
            {
                throw new InvalidOperationException($"Unknown symbol detected: {symbol}");
            }
        }
    }

    private static GameDataDocument LoadGameData()
    {
        string path = ResolveGameDataPath();
        string json = File.ReadAllText(path);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        List<SymbolDefinition> symbols = root.GetProperty("Symbols")
            .EnumerateArray()
            .Select(symbol => new SymbolDefinition(
                symbol.GetProperty("Id").GetInt32(),
                symbol.GetProperty("Name").GetString() ?? string.Empty,
                symbol.TryGetProperty("Flags", out JsonElement flags)
                    ? flags.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList()
                    : new List<string>()))
            .ToList();

        List<DisplayDefinition> displays = root.GetProperty("Displays")
            .EnumerateArray()
            .Select(display => new DisplayDefinition(
                display.GetProperty("Name").GetString() ?? string.Empty,
                display.GetProperty("SymbolSets").EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList()))
            .ToList();

        List<SymbolSetDefinition> symbolSets = root.GetProperty("SymbolSets")
            .EnumerateArray()
            .Select(set => new SymbolSetDefinition(
                set.GetProperty("Name").GetString() ?? string.Empty,
                set.GetProperty("Symbols").EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList()))
            .ToList();

        List<GameStageDefinition> stages = root.GetProperty("GameStages")
            .EnumerateArray()
            .Select(stage =>
            {
                JsonElement slot = stage.GetProperty("Slot");
                return new GameStageDefinition(
                    stage.GetProperty("Name").GetString() ?? string.Empty,
                    slot.GetProperty("Displays").EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList(),
                    slot.GetProperty("DisplayWeights").EnumerateArray().Select(x => x.GetInt32()).ToList());
            })
            .ToList();

        return new GameDataDocument(symbols, displays, symbolSets, stages);
    }

    private static string ResolveGameDataPath()
    {
        string root = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(root, "Data", "104463.json"),
            Path.Combine(root, "..", "..", "..", "..", "..", "Game", "Data", "104463.json"),
            Path.Combine(root, "..", "..", "..", "..", "..", "..", "Game", "Data", "104463.json")
        };

        foreach (string candidate in candidates)
        {
            string full = Path.GetFullPath(candidate);
            if (File.Exists(full))
            {
                return full;
            }
        }

        throw new FileNotFoundException("Unable to resolve Game Data file 104463.json.");
    }

    private sealed record GameDataDocument(
        IReadOnlyList<SymbolDefinition> Symbols,
        IReadOnlyList<DisplayDefinition> Displays,
        IReadOnlyList<SymbolSetDefinition> SymbolSets,
        IReadOnlyList<GameStageDefinition> GameStages);

    private sealed record SymbolDefinition(int Id, string Name, IReadOnlyList<string> Flags);

    private sealed record DisplayDefinition(string Name, IReadOnlyList<string> SymbolSets);

    private sealed record SymbolSetDefinition(string Name, IReadOnlyList<string> Symbols);

    private sealed record GameStageDefinition(
        string Name,
        IReadOnlyList<string> Displays,
        IReadOnlyList<int> DisplayWeights);
}
