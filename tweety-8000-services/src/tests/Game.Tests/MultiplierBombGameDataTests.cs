using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Game.Tests;

/// <summary>Config contract: multiplier bomb symbols must not appear on reel strips selectable in base game, and must appear where free spins can select.</summary>
public class MultiplierBombGameDataTests
{
    private static readonly int[] AllowedMultiplierDomain = { 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 25, 50, 100, 1000 };

    private static bool IsMultiplierBombSymbolName(string name) =>
        string.Equals(name, "MultiplierBomb", StringComparison.Ordinal) ||
        (name.StartsWith("MultiplierBomb", StringComparison.Ordinal) && name.Length > "MultiplierBomb".Length);

    [Fact]
    public void BaseGame_WeightedDisplays_HaveNoMultiplierBombOnReelStrips()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        IReadOnlyDictionary<string, string[]> displayToSymbolSets = BuildDisplayToSymbolSets(doc);
        IReadOnlyDictionary<string, string[]> symbolSetToSymbols = BuildSymbolSetToSymbols(doc);

        JsonElement baseStage = FindGameStage(doc.RootElement, "BaseGame");
        Assert.True(TryGetWeightedDisplayNames(baseStage, out List<string>? baseDisplays, out List<int>? baseWeights));
        List<string> baseDisplayNames = baseDisplays ?? throw new InvalidOperationException("BaseGame displays missing.");
        List<int> baseDisplayWeights = baseWeights ?? throw new InvalidOperationException("BaseGame weights missing.");

        for (int i = 0; i < baseDisplayNames.Count; i++)
        {
            if (baseDisplayWeights[i] <= 0)
            {
                continue;
            }

            Assert.False(
                DisplayContainsMultiplierBomb(baseDisplayNames[i], displayToSymbolSets, symbolSetToSymbols),
                $"BaseGame may select display '{baseDisplayNames[i]}' (weight {baseDisplayWeights[i]}) but it contains a multiplier bomb on a reel strip.");
        }
    }

    [Fact]
    public void FreeSpins_WeightedDisplays_IncludeMultiplierBombOnAtLeastOneStrip()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        IReadOnlyDictionary<string, string[]> displayToSymbolSets = BuildDisplayToSymbolSets(doc);
        IReadOnlyDictionary<string, string[]> symbolSetToSymbols = BuildSymbolSetToSymbols(doc);

        JsonElement fsStage = FindGameStage(doc.RootElement, "FreeSpins");
        Assert.True(TryGetWeightedDisplayNames(fsStage, out List<string>? fsDisplays, out List<int>? fsWeights));
        List<string> fsDisplayNames = fsDisplays ?? throw new InvalidOperationException("FreeSpins displays missing.");
        List<int> fsDisplayWeights = fsWeights ?? throw new InvalidOperationException("FreeSpins weights missing.");

        bool anyWeighted = false;
        bool anyHasBomb = false;
        for (int i = 0; i < fsDisplayNames.Count; i++)
        {
            if (fsDisplayWeights[i] <= 0)
            {
                continue;
            }

            anyWeighted = true;
            if (DisplayContainsMultiplierBomb(fsDisplayNames[i], displayToSymbolSets, symbolSetToSymbols))
            {
                anyHasBomb = true;
                break;
            }
        }

        Assert.True(anyWeighted, "FreeSpins stage should have at least one display with positive weight.");
        Assert.True(anyHasBomb, "FreeSpins weighted displays should include multiplier bomb symbols on reel strips.");
    }

    [Fact]
    public void MultiplierBombConfig_NormalPool_MatchesAllowedDomainExactly()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        JsonElement cfg = GetMultiplierBombConfig(doc);

        int[] values = cfg.GetProperty("MultiplierValues").EnumerateArray().Select(x => x.GetInt32()).ToArray();

        Assert.Equal(AllowedMultiplierDomain, values);
    }

    [Fact]
    public void MultiplierBombConfig_SuperPool_ValuesAreAtLeast20_AndMapped()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        JsonElement cfg = GetMultiplierBombConfig(doc);
        Dictionary<int, string> map = ParseMultiplierMap(cfg);

        int[] superValues = cfg.GetProperty("SuperMultiplierValues").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        Assert.NotEmpty(superValues);
        Assert.All(superValues, value => Assert.True(value >= 20, $"Super multiplier value {value} must be >= 20."));

        foreach (int value in superValues)
        {
            Assert.True(map.ContainsKey(value), $"Super multiplier value '{value}' must exist in MultiplierBombSymbolMap.");
        }
    }

    [Fact]
    public void MultiplierBombConfig_MapAndWeights_AreInternallyConsistent()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        JsonElement cfg = GetMultiplierBombConfig(doc);
        Dictionary<int, string> map = ParseMultiplierMap(cfg);
        HashSet<string> symbolNames = ParseSymbolNames(doc);

        int[] normalValues = cfg.GetProperty("MultiplierValues").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        int[] normalWeights = cfg.GetProperty("MultiplierWeights").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        int[] superValues = cfg.GetProperty("SuperMultiplierValues").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        int[] superWeights = cfg.GetProperty("SuperMultiplierWeights").EnumerateArray().Select(x => x.GetInt32()).ToArray();

        Assert.Equal(normalValues.Length, normalWeights.Length);
        Assert.Equal(superValues.Length, superWeights.Length);
        Assert.All(normalWeights, weight => Assert.True(weight > 0, "All normal multiplier weights must be positive."));
        Assert.All(superWeights, weight => Assert.True(weight > 0, "All super multiplier weights must be positive."));

        Assert.Equal(map.Count, map.Values.Distinct(StringComparer.Ordinal).Count());

        foreach (int value in normalValues)
        {
            Assert.True(map.ContainsKey(value), $"Normal multiplier value '{value}' must exist in MultiplierBombSymbolMap.");
        }

        foreach ((int value, string symbolName) in map)
        {
            Assert.True(symbolNames.Contains(symbolName), $"Mapped symbol '{symbolName}' for multiplier '{value}' must exist in Symbols config.");
        }
    }

    private static JsonElement FindGameStage(JsonElement root, string stageName)
    {
        JsonElement stages = root.GetProperty("GameStages");
        foreach (JsonElement stage in stages.EnumerateArray())
        {
            if (stage.GetProperty("Name").GetString() == stageName)
            {
                return stage;
            }
        }

        throw new InvalidOperationException($"Game stage '{stageName}' not found.");
    }

    private static bool TryGetWeightedDisplayNames(JsonElement stage, out List<string>? displays, out List<int>? weights)
    {
        displays = null;
        weights = null;
        if (!stage.TryGetProperty("Slot", out JsonElement slot))
        {
            return false;
        }

        if (!slot.TryGetProperty("Displays", out JsonElement dispEl) ||
            !slot.TryGetProperty("DisplayWeights", out JsonElement wEl))
        {
            return false;
        }

        displays = dispEl.EnumerateArray().Select(x => x.GetString()!).ToList();
        weights = wEl.EnumerateArray().Select(x => x.GetInt32()).ToList();
        return displays.Count == weights.Count && displays.Count > 0;
    }

    private static IReadOnlyDictionary<string, string[]> BuildDisplayToSymbolSets(JsonDocument doc)
    {
        var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (JsonElement d in doc.RootElement.GetProperty("Displays").EnumerateArray())
        {
            string name = d.GetProperty("Name").GetString()!;
            string[] sets = d.GetProperty("SymbolSets").EnumerateArray().Select(x => x.GetString()!).ToArray();
            map[name] = sets;
        }

        return map;
    }

    private static IReadOnlyDictionary<string, string[]> BuildSymbolSetToSymbols(JsonDocument doc)
    {
        var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (JsonElement s in doc.RootElement.GetProperty("SymbolSets").EnumerateArray())
        {
            string name = s.GetProperty("Name").GetString()!;
            string[] symbols = s.GetProperty("Symbols").EnumerateArray().Select(x => x.GetString()!).ToArray();
            map[name] = symbols;
        }

        return map;
    }

    private static bool DisplayContainsMultiplierBomb(
        string displayName,
        IReadOnlyDictionary<string, string[]> displayToSymbolSets,
        IReadOnlyDictionary<string, string[]> symbolSetToSymbols)
    {
        if (!displayToSymbolSets.TryGetValue(displayName, out string[]? setNames))
        {
            throw new InvalidOperationException($"Display '{displayName}' not found in Displays.");
        }

        foreach (string setName in setNames)
        {
            if (!symbolSetToSymbols.TryGetValue(setName, out string[]? symbols))
            {
                throw new InvalidOperationException($"Symbol set '{setName}' not found.");
            }

            if (symbols.Any(IsMultiplierBombSymbolName))
            {
                return true;
            }
        }

        return false;
    }

    private static JsonElement GetMultiplierBombConfig(JsonDocument doc)
    {
        if (TryFindPropertyRecursive(doc.RootElement, "MultiplierBombConfig", out JsonElement config))
        {
            return config;
        }
        throw new InvalidOperationException("Game data missing 'MultiplierBombConfig' section.");
    }

    private static bool TryFindPropertyRecursive(JsonElement element, string propertyName, out JsonElement found)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.Ordinal))
                {
                    found = property.Value;
                    return true;
                }

                if (TryFindPropertyRecursive(property.Value, propertyName, out found))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (TryFindPropertyRecursive(item, propertyName, out found))
                {
                    return true;
                }
            }
        }

        found = default;
        return false;
    }

    private static Dictionary<int, string> ParseMultiplierMap(JsonElement multiplierBombConfig)
    {
        var map = new Dictionary<int, string>();
        foreach (JsonProperty kv in multiplierBombConfig.GetProperty("MultiplierBombSymbolMap").EnumerateObject())
        {
            if (!int.TryParse(kv.Name, out int value))
            {
                throw new InvalidOperationException($"Multiplier map key '{kv.Name}' is not a valid integer.");
            }

            map[value] = kv.Value.GetString() ?? string.Empty;
        }

        return map;
    }

    private static HashSet<string> ParseSymbolNames(JsonDocument doc)
    {
        return doc.RootElement
            .GetProperty("Symbols")
            .EnumerateArray()
            .Select(s => s.GetProperty("Name").GetString() ?? string.Empty)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string ResolveGameDataPath(string fileName)
    {
        string[] candidates =
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Game/Data", fileName)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../src/Game/Data", fileName)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, fileName))
        };

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate game data file '{fileName}'.", candidates[0]);
    }
}
