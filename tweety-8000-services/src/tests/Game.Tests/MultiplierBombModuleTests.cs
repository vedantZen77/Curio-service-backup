using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json;
using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Configuration.Data;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;

public class MultiplierBombModuleTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Lazy<SymbolsConfig> BombTestSymbols = new(BuildBombTestSymbols);

    private static SymbolsConfig BuildBombTestSymbols()
    {
        SymbolConfigData[] datas =
        {
            new SymbolConfigData { Id = 1, Name = "Low1", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 2, Name = "Low2", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 3, Name = "Low3", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 4, Name = "Low4", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 5, Name = "High2", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 10, Name = "MultiplierBomb", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 11, Name = "MultiplierBomb2x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 12, Name = "MultiplierBomb3x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 13, Name = "MultiplierBomb4x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 14, Name = "MultiplierBomb5x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 15, Name = "MultiplierBomb8x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 16, Name = "MultiplierBomb10x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 17, Name = "MultiplierBomb1000x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
        };

        return new SymbolsConfig(datas.ToList());
    }

    private static SymbolConfig Sym(string name) => BombTestSymbols.Value.Get(name);

    private static object CreateTokensFromGameDataJson()
    {
        string path = ResolveGameDataPath("104463.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement tokenArray = doc.RootElement.GetProperty("Tokens");
        Type tokensType = typeof(GameState).GetProperty("Tokens", InstanceFlags)!.PropertyType;
        var dataList = new List<TokenConfigData>();
        foreach (JsonElement el in tokenArray.EnumerateArray())
        {
            dataList.Add(new TokenConfigData
            {
                Id = el.GetProperty("Id").GetInt32(),
                Name = el.GetProperty("Name").GetString() ?? string.Empty,
                DefaultValue = el.TryGetProperty("DefaultValue", out JsonElement dv) ? dv.GetInt64() : 0L,
            });
        }

        var initialValues = new Dictionary<int, long>();
        foreach (TokenConfigData d in dataList)
        {
            initialValues[d.Id] = d.DefaultValue;
        }

        Type? tokensConfigType = typeof(TokenConfig).Assembly.GetType("Anvil.Core.Engine.Configuration.TokensConfig")
            ?? typeof(TokenConfig).Assembly.GetTypes().FirstOrDefault(t => t.Name == "TokensConfig");
        if (tokensConfigType == null)
        {
            throw new InvalidOperationException("Could not resolve TokensConfig type.");
        }

        object tokensConfig;
        try
        {
            tokensConfig = Activator.CreateInstance(tokensConfigType, new object[] { dataList })!;
        }
        catch
        {
            tokensConfig = Activator.CreateInstance(tokensConfigType, new object[] { dataList.ToArray() })!;
        }

        return Activator.CreateInstance(tokensType, tokensConfig, initialValues)!;
    }

    private static object CreateInGameProgressFromGameDataJson()
    {
        Assembly asm = typeof(TokenConfigData).Assembly;
        Type? itemDataType = asm.GetTypes().FirstOrDefault(t => t.Name == "InGameProgressItemConfigData")
            ?? asm.GetTypes().FirstOrDefault(t => t.Name.Contains("InGameProgress", StringComparison.Ordinal) && t.Name.EndsWith("ConfigData", StringComparison.Ordinal));
        if (itemDataType == null)
        {
            throw new InvalidOperationException("Could not resolve InGameProgress item config data type.");
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ResolveGameDataPath("104463.json")));
        JsonElement igpArr = doc.RootElement.GetProperty("InGameProgress");
        var itemDataList = new List<object>();
        var initial = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonElement el in igpArr.EnumerateArray())
        {
            object item = Activator.CreateInstance(itemDataType)!;
            string name = el.GetProperty("Name").GetString() ?? string.Empty;
            string defVal = el.GetProperty("DefaultValue").GetString() ?? string.Empty;
            SetReflectedMember(item, "Name", name);
            SetReflectedMember(item, "DefaultValue", defVal);
            if (el.TryGetProperty("Visibility", out JsonElement vis))
            {
                SetReflectedEnumMember(item, "Visibility", vis.GetString());
            }

            if (el.TryGetProperty("Reset", out JsonElement reset))
            {
                SetReflectedEnumMember(item, "Reset", reset.GetString());
            }

            itemDataList.Add(item);
            initial[name] = defVal;
        }

        Type igpType = typeof(GameState).GetProperty("InGameProgress", InstanceFlags)!.PropertyType;
        Type? igpConfigType = asm.GetType("Anvil.Core.Engine.Configuration.InGameProgressConfig")
            ?? asm.GetTypes().FirstOrDefault(t => t.Name == "InGameProgressConfig");
        if (igpConfigType == null)
        {
            throw new InvalidOperationException("Could not resolve InGameProgressConfig type.");
        }

        Type listType = typeof(List<>).MakeGenericType(itemDataType);
        IList typedList = (IList)Activator.CreateInstance(listType)!;
        foreach (object o in itemDataList)
        {
            typedList.Add(o);
        }

        object igpConfig;
        try
        {
            igpConfig = Activator.CreateInstance(igpConfigType, typedList)!;
        }
        catch
        {
            Array arr = Array.CreateInstance(itemDataType, itemDataList.Count);
            for (int i = 0; i < itemDataList.Count; i++)
            {
                arr.SetValue(itemDataList[i], i);
            }

            igpConfig = Activator.CreateInstance(igpConfigType, arr)!;
        }

        return Activator.CreateInstance(igpType, igpConfig, initial)!;
    }

    private static void SetReflectedMember(object target, string memberName, string value)
    {
        Type t = target.GetType();
        PropertyInfo? prop = t.GetProperty(memberName, InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, value);
            return;
        }

        FieldInfo? field = t.GetField(memberName, InstanceFlags);
        field?.SetValue(target, value);
    }

    private static void SetReflectedEnumMember(object target, string memberName, string? enumText)
    {
        if (string.IsNullOrEmpty(enumText))
        {
            return;
        }

        Type t = target.GetType();
        PropertyInfo? prop = t.GetProperty(memberName, InstanceFlags);
        Type? enumType = prop?.PropertyType ?? t.GetField(memberName, InstanceFlags)?.FieldType;
        if (enumType == null || !enumType.IsEnum)
        {
            return;
        }

        object enumVal = Enum.Parse(enumType, enumText, ignoreCase: true);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, enumVal);
            return;
        }

        t.GetField(memberName, InstanceFlags)?.SetValue(target, enumVal);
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

    [Fact]
    public void TrackBombs_PersistsIdentityBombValue_AcrossCallsWithoutReset()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id5 = Sym("MultiplierBomb5x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id5 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(3, 1, new[] { id5, Sym("Low2"), Sym("Low3") }), scratch);

        module.TrackBombs(state, new FixedRandom());
        Assert.Equal(5, scratch.MultiplierBombPositions![0]);

        module.TrackBombs(state, new FixedRandom());
        Assert.Single(scratch.MultiplierBombPositions);
        Assert.Equal(5, scratch.MultiplierBombPositions[0]);
    }

    [Fact]
    public void TrackBombs_AddsNewBombIndex_AndKeepsExisting()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        SymbolConfig id4 = Sym("MultiplierBomb4x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2, id4 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();

        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(4, 1, new[] { id2, Sym("Low2"), Sym("Low3"), Sym("Low4") }), scratch);
        module.TrackBombs(state, new FixedRandom());
        Assert.Equal(2, scratch.MultiplierBombPositions![0]);

        typeof(GameState).GetProperty("Display", InstanceFlags)!.SetValue(state, CreateDisplay(4, 1, new[] { id2, Sym("Low2"), id4, Sym("Low4") }));
        module.TrackBombs(state, new FixedRandom());

        Assert.Equal(2, scratch.MultiplierBombPositions.Count);
        Assert.Equal(2, scratch.MultiplierBombPositions[0]);
        Assert.Equal(4, scratch.MultiplierBombPositions[2]);
    }

    [Fact]
    public void TrackBombs_PrunesIndexes_WhenBombNoLongerOnDisplay()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id3 = Sym("MultiplierBomb3x");
        SymbolConfig id8 = Sym("MultiplierBomb8x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id3, id8 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();

        var display1 = CreateDisplay(3, 1, new[] { id3, id8, Sym("Low2") });
        GameState state = CreateState(CreateStage("FreeSpins"), display1, scratch);
        module.TrackBombs(state, new FixedRandom());
        Assert.Equal(2, scratch.MultiplierBombPositions!.Count);
        Assert.Equal(3, scratch.MultiplierBombPositions[0]);
        Assert.Equal(8, scratch.MultiplierBombPositions[1]);

        typeof(GameState).GetProperty("Display", InstanceFlags)!.SetValue(state, CreateDisplay(3, 1, new[] { id3, Sym("Low2"), Sym("Low3") }));
        module.TrackBombs(state, new FixedRandom());

        Assert.Single(scratch.MultiplierBombPositions);
        Assert.Equal(3, scratch.MultiplierBombPositions[0]);
    }

    [Fact]
    public void ReplaceSymbolsWithMultiplierIdentity_ReplacesTrigger_WithMappedSymbol()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 }, normalMultipliers: new[] { 2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(2, 1, new[] { trigger, Sym("Low2") }), scratch);

        module.TrackBombs(state, new FixedRandom());
        Assert.True(scratch.MultiplierBombPositions!.ContainsKey(0));
        Assert.Equal(2, scratch.MultiplierBombPositions[0]);

        module.ReplaceSymbolsWithMultiplierIdentity(state);
        Assert.Contains(0, state.Display.MatchSymbol(id2).Select(x => x.Index));
    }

    [Fact]
    public void ReplaceSymbolsWithMultiplierIdentity_Skips_WhenMultiplierNotInMap()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 }, normalMultipliers: new[] { 999 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { trigger }), scratch);

        module.TrackBombs(state, new FixedRandom());
        Assert.Equal(999, scratch.MultiplierBombPositions![0]);
        module.ReplaceSymbolsWithMultiplierIdentity(state);
        Assert.Contains(0, state.Display.MatchSymbol(trigger).Select(x => x.Index));
    }

    [Fact]
    public void ApplyMultiplierBombs_AccumulatesWin_MidTumble_DoesNotFinalize()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id5 = Sym("MultiplierBomb5x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id5 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(2, 1, new[] { id5, Sym("Low2") }), scratch);
        module.TrackBombs(state, new FixedRandom());

        var payouts = new List<IReadOnlyPayout> { new TestPayout { Amount = 100, Reason = "Win" } };
        module.ApplyMultiplierBombs(state, payouts);

        Assert.Equal(100, scratch.MultiplierBombAccumulatedWin);
        Assert.Equal(0, scratch.MultiplierBombAppliedTotal);
    }

    [Fact]
    public void ApplyMultiplierBombs_Finalizes_WhenNoWin_AndClearsAccumulated()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id5 = Sym("MultiplierBomb5x");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id5, id2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(3, 1, new[] { id5, id2, Sym("Low2") }), scratch);
        module.TrackBombs(state, new FixedRandom());

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 200, Reason = "A" } });
        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 0, Reason = "End" } });

        Assert.Equal(0, scratch.MultiplierBombAccumulatedWin);
        Assert.Equal(7, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(7, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal(2, GetToken(state, Token.MultiplierBombCount));
        Assert.Equal("0:5,1:2", state.InGameProgress.Get("MultiplierBombData"));
    }

    [Fact]
    public void ApplyMultiplierBombs_DoesNotApplyBonusTwice_WhenAlreadyApplied()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id10 = Sym("MultiplierBomb10x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id10 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { id10 }), scratch);
        module.TrackBombs(state, new FixedRandom());

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 50, Reason = "W" } });
        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 0 } });
        int appliedAfterFirst = scratch.MultiplierBombAppliedTotal;
        long tokenBombTotalAfterFirst = GetToken(state, Token.MultiplierBombTotal);

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 0 } });

        Assert.Equal(appliedAfterFirst, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(tokenBombTotalAfterFirst, GetToken(state, Token.MultiplierBombTotal));
    }

    [Fact]
    public void ApplyMultiplierBombs_WithNoBombs_ClearsTokensPath()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { MultiplierBombPositions = new Dictionary<int, int>() };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { Sym("Low2") }), scratch);
        SetToken(state, Token.MultiplierBombTotal, 99);
        SetToken(state, Token.MultiplierBombCount, 3);

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 100 } });

        Assert.Equal(0, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal(0, GetToken(state, Token.MultiplierBombCount));
    }

    [Fact]
    public void Reset_ClearsScratchTokensAndIGP()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch
        {
            MultiplierBombPositions = new Dictionary<int, int> { [0] = 2, [1] = 3 },
            MultiplierBombAppliedTotal = 5,
            MultiplierBombAccumulatedWin = 400
        };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { id2 }), scratch);
        SetToken(state, Token.MultiplierBombTotal, 10);
        SetToken(state, Token.MultiplierBombCount, 2);
        SetInGameProgress(state, "MultiplierBombData", "0:2,1:3");

        module.Reset(state);

        Assert.Empty(scratch.MultiplierBombPositions!);
        Assert.Equal(0, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(0, scratch.MultiplierBombAccumulatedWin);
        Assert.Equal(0, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal(0, GetToken(state, Token.MultiplierBombCount));
    }

    [Fact]
    public void Module_NoOps_WhenConfigDisabled()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 }, enabled: false);
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(2, 1, new[] { id2, trigger }), scratch);

        module.TrackBombs(state, new FixedRandom());
        module.ReplaceSymbolsWithMultiplierIdentity(state);
        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 100 } });
        module.Reset(state);

        Assert.True(scratch.MultiplierBombPositions == null || scratch.MultiplierBombPositions.Count == 0);
    }

    [Fact]
    public void TrackBombs_SuperMode_UsesSuperMultiplierSet_WhenIGPFlagSet()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 }, superMultipliers: new[] { 500 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { trigger }), scratch);
        SetInGameProgress(state, "BuySuperFreeSpins", "1");

        module.TrackBombs(state, new FixedRandom());
        Assert.Equal(500, scratch.MultiplierBombPositions![0]);
    }

    [Fact]
    public void TrackBombs_TriggerSymbol_AssignsConfiguredRandomMultiplier()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id25 = Sym("MultiplierBomb5x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id25 }, normalMultipliers: new[] { 25 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { trigger }), scratch);

        module.TrackBombs(state, new FixedRandom());

        Assert.Equal(25, scratch.MultiplierBombPositions![0]);
    }

    [Fact]
    public void TrackBombs_MixedTriggerAndIdentity_UsesExpectedMultiplierSources()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id8 = Sym("MultiplierBomb8x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id8 }, normalMultipliers: new[] { 50 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(2, 1, new[] { trigger, id8 }), scratch);

        module.TrackBombs(state, new FixedRandom());

        Assert.Equal(50, scratch.MultiplierBombPositions![0]);
        Assert.Equal(8, scratch.MultiplierBombPositions[1]);
    }

    [Fact]
    public void ApplyMultiplierBombs_SumsMultipleBombs_WithSameMultiplierValue()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(3, 1, new[] { id2, id2, Sym("Low2") }), scratch);
        module.TrackBombs(state, new FixedRandom());

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 100 } });
        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 0 } });

        int expectedMult = 2 + 2;
        Assert.Equal(expectedMult, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(expectedMult, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal("0:2,1:2", state.InGameProgress.Get("MultiplierBombData"));
    }

    [Fact]
    public void ApplyMultiplierBombs_IgnoresNonPositivePayoutAmounts_ForAccumulation()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id5 = Sym("MultiplierBomb5x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id5 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { id5 }), scratch);
        module.TrackBombs(state, new FixedRandom());

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout>
        {
            new TestPayout { Amount = 120, Reason = "Cluster" },
            new TestPayout { Amount = 0, Reason = "NoWin" },
            new TestPayout { Amount = -50, Reason = "Adjustment" }
        });
        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout>());

        Assert.Equal(5, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(5, GetToken(state, Token.MultiplierBombTotal));
    }

    [Fact]
    public void ApplyMultiplierBombs_WithNoPositiveSequenceWin_DoesNotFinalize()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id10 = Sym("MultiplierBomb10x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id10 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { id10 }), scratch);
        module.TrackBombs(state, new FixedRandom());

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout>
        {
            new TestPayout { Amount = 0, Reason = "NoWin" }
        });

        Assert.Equal(0, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(0, scratch.MultiplierBombAccumulatedWin);
        Assert.Equal(10, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal(1, GetToken(state, Token.MultiplierBombCount));
    }

    [Fact]
    public void ApplyMultiplierBombs_EmptyPayoutList_FinalizesUsingAccumulatedWin()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id3 = Sym("MultiplierBomb3x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id3 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        Scratch scratch = new Scratch { SuppressMultiplierBombPayoutForUnitTest = true };
        GameState state = CreateState(CreateStage("FreeSpins"), CreateDisplay(1, 1, new[] { id3 }), scratch);
        module.TrackBombs(state, new FixedRandom());
        scratch.MultiplierBombAccumulatedWin = 75;

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout>());

        Assert.Equal(3, scratch.MultiplierBombAppliedTotal);
        Assert.Equal(0, scratch.MultiplierBombAccumulatedWin);
    }

    [Fact]
    public void ApplyMultiplierBombs_NoOps_WhenEventScratchIsNotScratchType()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig id2 = Sym("MultiplierBomb2x");
        MultiplierBombConfig config = CreateMultiplierBombConfig(trigger, new[] { id2 });
        MultiplierBombModule module = new MultiplierBombModule(config);
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        typeof(GameState).GetProperty("EventScratch", InstanceFlags)!.SetValue(state, new object());
        InitializeTokens(state);
        InitializeInGameProgress(state);

        module.ApplyMultiplierBombs(state, new List<IReadOnlyPayout> { new TestPayout { Amount = 100 } });
        module.TrackBombs(state, new FixedRandom());
        module.ReplaceSymbolsWithMultiplierIdentity(state);

        Assert.Equal(0, GetToken(state, Token.MultiplierBombTotal));
        Assert.Equal(0, GetToken(state, Token.MultiplierBombCount));
    }

    private static MultiplierBombConfig CreateMultiplierBombConfig(
        SymbolConfig triggerSymbol,
        SymbolConfig[] identitySymbols,
        int[]? normalMultipliers = null,
        int[]? superMultipliers = null,
        bool enabled = true)
    {
        MultiplierBombConfig config =
            (MultiplierBombConfig)FormatterServices.GetUninitializedObject(typeof(MultiplierBombConfig));
        int[] normals = normalMultipliers ?? new[] { 2, 3, 4 };
        SetField(config, "_normalMultiplierSet", new WeightedSet<int>(normals, Enumerable.Repeat(1u, normals.Length).ToArray()));
        int[] supers = superMultipliers ?? new[] { 500 };
        SetField(config, "_superMultiplierSet", new WeightedSet<int>(supers, Enumerable.Repeat(1u, supers.Length).ToArray()));
        SetField(config, "_triggerSymbol", triggerSymbol);
        var map = new Dictionary<int, SymbolConfig>();
        foreach (SymbolConfig? sym in identitySymbols)
        {
            if (sym == null)
            {
                continue;
            }

            int? m = GuessMultiplierFromName(sym.Name);
            if (m.HasValue)
            {
                map[m.Value] = sym;
            }
        }

        SetField(config, "_symbolMap", map);
        SetField(config, "<Enabled>k__BackingField", enabled);
        return config;
    }

    private static int? GuessMultiplierFromName(string name)
    {
        if (name.StartsWith("MultiplierBomb", StringComparison.Ordinal) && name.Length > "MultiplierBomb".Length)
        {
            string suffix = name["MultiplierBomb".Length..];
            if (suffix.EndsWith("x", StringComparison.OrdinalIgnoreCase))
            {
                suffix = suffix[..^1];
            }

            if (int.TryParse(suffix, out int v))
            {
                return v;
            }
        }

        return null;
    }

    private static GameStageConfig CreateStage(string stageName)
    {
        GameStageConfig stage = (GameStageConfig)FormatterServices.GetUninitializedObject(typeof(GameStageConfig));
        SetField(stage, "<Name>k__BackingField", stageName);
        return stage;
    }

    private static Display CreateDisplay(int columns, int rows, SymbolConfig[] symbols)
    {
        return (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { columns, rows, symbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;
    }

    private static GameState CreateState(GameStageConfig stage, Display display, Scratch scratch)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        typeof(GameState).GetProperty("Display", InstanceFlags)!.SetValue(state, display);
        typeof(GameState).GetProperty("EventScratch", InstanceFlags)!.SetValue(state, scratch);

        FieldInfo stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!;
        object stages = FormatterServices.GetUninitializedObject(stagesField.FieldType);
        stagesField.FieldType.GetProperty("Current", InstanceFlags)!.SetValue(stages, stage);

        PropertyInfo? stateProperty = stagesField.FieldType.GetProperty("State", InstanceFlags);
        if (stateProperty != null)
        {
            Type groupStateType = stateProperty.PropertyType;
            object groupState = FormatterServices.GetUninitializedObject(groupStateType);

            TrySetBackingField(groupState, "<Financials>k__BackingField");
            TrySetBackingField(groupState, "<FreeSpins>k__BackingField");
            TrySetBackingField(groupState, "<StickySymbols>k__BackingField");
            TrySetBackingField(groupState, "_data");

            stateProperty.SetValue(stages, groupState);
        }

        stagesField.SetValue(state, stages);

        InitializeInGameProgress(state);
        InitializeTokens(state);
        return state;
    }

    private static void TrySetBackingField(object target, string fieldName)
    {
        FieldInfo? field = target.GetType().GetField(fieldName, InstanceFlags);
        if (field == null)
        {
            return;
        }

        object? value = field.FieldType.IsValueType
            ? Activator.CreateInstance(field.FieldType)
            : FormatterServices.GetUninitializedObject(field.FieldType);
        field.SetValue(target, value);
    }

    private static void InitializeInGameProgress(GameState state)
    {
        object igpInstance = CreateInGameProgressFromGameDataJson();
        PropertyInfo? prop = typeof(GameState).GetProperty("InGameProgress", InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(state, igpInstance);
            return;
        }

        typeof(GameState).GetField("<InGameProgress>k__BackingField", InstanceFlags)?.SetValue(state, igpInstance);
    }

    private static void InitializeTokens(GameState state)
    {
        object tokensInstance = CreateTokensFromGameDataJson();
        PropertyInfo? prop = typeof(GameState).GetProperty("Tokens", InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(state, tokensInstance);
            return;
        }

        typeof(GameState).GetField("<Tokens>k__BackingField", InstanceFlags)?.SetValue(state, tokensInstance);
    }

    private static void InitializeDictionaryFields(Type ownerType, object instance)
    {
        foreach (FieldInfo field in ownerType.GetFields(InstanceFlags))
        {
            if (!typeof(IDictionary).IsAssignableFrom(field.FieldType))
            {
                continue;
            }

            object? dictionary = TryCreateDictionary(field.FieldType);
            if (dictionary != null)
            {
                field.SetValue(instance, dictionary);
            }
        }
    }

    private static object? TryCreateDictionary(Type dictionaryType)
    {
        if (!dictionaryType.IsAbstract && dictionaryType.GetConstructor(Type.EmptyTypes) != null)
        {
            return Activator.CreateInstance(dictionaryType);
        }

        if (dictionaryType.IsGenericType)
        {
            Type genericDefinition = dictionaryType.GetGenericTypeDefinition();
            if (genericDefinition == typeof(Dictionary<,>) || genericDefinition == typeof(IDictionary<,>))
            {
                Type[] args = dictionaryType.GetGenericArguments();
                return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(args));
            }
        }

        return typeof(IDictionary).IsAssignableFrom(dictionaryType) ? new Hashtable() : null;
    }

    private static void SetInGameProgress(GameState state, string key, string value)
    {
        if (state.InGameProgress == null)
        {
            return;
        }

        try
        {
            state.InGameProgress.Set(key, value);
            return;
        }
        catch (ArgumentException)
        {
        }

        object igp = state.InGameProgress;
        foreach (FieldInfo field in igp.GetType().GetFields(InstanceFlags))
        {
            if (!typeof(IDictionary).IsAssignableFrom(field.FieldType))
            {
                continue;
            }

            IDictionary? dictionary = field.GetValue(igp) as IDictionary;
            if (dictionary == null)
            {
                dictionary = TryCreateDictionary(field.FieldType) as IDictionary;
                if (dictionary == null)
                {
                    continue;
                }

                field.SetValue(igp, dictionary);
            }

            dictionary[key] = value;
            return;
        }
    }

    private static void SetToken(GameState state, Token token, long value)
    {
        state.Tokens?.Set(token, value);
    }

    private static long GetToken(GameState state, Token token)
    {
        return state.Tokens?.Get(token) ?? 0;
    }

    private static void SetField(object target, string fieldName, object? value)
    {
        target.GetType().GetField(fieldName, InstanceFlags)?.SetValue(target, value);
    }

    private sealed class TestPayout : IReadOnlyPayout
    {
        public int Id { get; set; }
        public int Type { get; set; }
        public string Reason { get; set; } = string.Empty;
        public long Amount { get; set; }
        public int Multiplier { get; set; }
        public int Payline { get; set; }
        public string? PaylineDefinition { get; set; }
        public int Ways { get; set; }
        public List<int> IndexesInternal { get; } = new();
        public IReadOnlyList<int> Indexes => IndexesInternal;

        public IReadOnlyPayout DeepClone()
        {
            var clone = new TestPayout
            {
                Id = Id,
                Type = Type,
                Reason = Reason,
                Amount = Amount,
                Multiplier = Multiplier,
                Payline = Payline,
                PaylineDefinition = PaylineDefinition,
                Ways = Ways
            };
            clone.IndexesInternal.AddRange(IndexesInternal);
            return clone;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }
}
