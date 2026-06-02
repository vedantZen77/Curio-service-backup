using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Xunit;

namespace Game.Tests;

public class MaxWaysConfigValidationTests
{
    [Fact]
    public void MegaWaysReferencedDisplays_AreFixed6x5With30Symbols()
    {
        GameDataDocument data = LoadGameData();
        Dictionary<string, DisplayDefinition> displaysByName = data.Displays
            .ToDictionary(display => display.Name, StringComparer.Ordinal);

        IReadOnlyList<string> referencedDisplayNames = data.MegaWaysConfig
            .Select(config => config.Display)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(referencedDisplayNames);
        foreach (string displayName in referencedDisplayNames)
        {
            Assert.True(displaysByName.TryGetValue(displayName, out DisplayDefinition? display));
            Assert.NotNull(display);
            Assert.Equal(6, display!.Columns);
            Assert.Equal(5, display.Rows);
            Assert.Equal(30, display.Columns * display.Rows);
        }
    }

    [Fact]
    public void MegaWaysConfig_UsesKnownDisplays_AndMaintains6ColumnDensityWeights()
    {
        GameDataDocument data = LoadGameData();
        HashSet<string> displayNames = data.Displays.Select(display => display.Name).ToHashSet(StringComparer.Ordinal);

        foreach (MegaWaysDefinition reelConfig in data.MegaWaysConfig)
        {
            Assert.Contains(reelConfig.Display, displayNames);
            Assert.NotEmpty(reelConfig.DisplayDensityConfig);

            foreach (DisplayDensityDefinition density in reelConfig.DisplayDensityConfig)
            {
                Assert.All(density.Density, d => Assert.InRange(d, 2, 5));
                Assert.Equal(6, density.DensityWeights.Count);
                Assert.All(density.DensityWeights, row => Assert.Equal(density.Density.Count, row.Count));
            }
        }
    }

    [Fact]
    public void DisplayDensityConfig_Throws_WhenDensityArrayIsEmpty()
    {
        DisplayDensityConfigData invalid = new DisplayDensityConfigData
        {
            Type = "Weak",
            Weight = 1,
            Density = Array.Empty<int>(),
            DensityWeights = new[]
            {
                new uint[] { 1 }
            }
        };

        ArgumentException ex = Assert.Throws<ArgumentException>(() => new DisplayDensityConfig(invalid));
        Assert.Contains("Density array cannot be null or empty", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DisplayDensityConfig_Throws_WhenDensityWeightsRowLengthMismatch()
    {
        DisplayDensityConfigData invalid = new DisplayDensityConfigData
        {
            Type = "Weak",
            Weight = 1,
            Density = new[] { 5, 4 },
            DensityWeights = new[]
            {
                new uint[] { 100, 200 },
                new uint[] { 100 }
            }
        };

        ArgumentException ex = Assert.Throws<ArgumentException>(() => new DisplayDensityConfig(invalid));
        Assert.Contains("DensityWeights[1]", ex.Message, StringComparison.Ordinal);
    }

    private static GameDataDocument LoadGameData()
    {
        string dataPath = ResolveGameDataPath();
        string json = File.ReadAllText(dataPath);
        JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        List<DisplayDefinition> displays = root.GetProperty("Displays")
            .EnumerateArray()
            .Select(display => new DisplayDefinition(
                display.GetProperty("Name").GetString() ?? string.Empty,
                display.GetProperty("Columns").GetInt32(),
                display.GetProperty("Rows").GetInt32()))
            .ToList();

        List<MegaWaysDefinition> megaWays = root.GetProperty("Logic").GetProperty("MegaWaysConfig")
            .EnumerateArray()
            .Select(config => new MegaWaysDefinition(
                config.GetProperty("Display").GetString() ?? string.Empty,
                config.GetProperty("DisplayDensityConfig").EnumerateArray()
                    .Select(density => new DisplayDensityDefinition(
                        density.GetProperty("Density").EnumerateArray().Select(x => x.GetInt32()).ToList(),
                        density.GetProperty("DensityWeights").EnumerateArray()
                            .Select(row => row.EnumerateArray().Select(x => x.GetUInt32()).ToList())
                            .ToList()))
                    .ToList()))
            .ToList();

        return new GameDataDocument(displays, megaWays);
    }

    private static string ResolveGameDataPath()
    {
        string root = AppContext.BaseDirectory;
        string[] candidatePaths =
        {
            Path.Combine(root, "Data", "104463.json"),
            Path.Combine(root, "..", "..", "..", "..", "..", "Game", "Data", "104463.json"),
            Path.Combine(root, "..", "..", "..", "..", "..", "..", "Game", "Data", "104463.json")
        };

        foreach (string candidate in candidatePaths)
        {
            string fullPath = Path.GetFullPath(candidate);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        throw new FileNotFoundException("Unable to resolve Game Data file 104463.json.");
    }

    private sealed record GameDataDocument(
        IReadOnlyList<DisplayDefinition> Displays,
        IReadOnlyList<MegaWaysDefinition> MegaWaysConfig);

    private sealed record DisplayDefinition(string Name, int Columns, int Rows);

    private sealed record MegaWaysDefinition(
        string Display,
        IReadOnlyList<DisplayDensityDefinition> DisplayDensityConfig);

    private sealed record DisplayDensityDefinition(
        IReadOnlyList<int> Density,
        IReadOnlyList<IReadOnlyList<uint>> DensityWeights);
}
