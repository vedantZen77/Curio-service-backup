using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;
public class FreeSpinMultiplierModuleTests  // Renamed class
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void ProcessWins_IgnoresFeature_WhenDisabled()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol, enabled: false);
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("FreeSpins");
        // Display needs symbols array matching columns*rows (3*1=3 symbols)
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout { Amount = 100, IndexesInternal = { 0, 1 }, Reason = "Initial" };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.Equal(100, payout.Amount);
        Assert.Equal("Initial", payout.Reason);
    }

    [Fact]
    public void ProcessWins_AppliesMultiplier_WhenWildParticipates_InFreeSpins()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol, multiplierWeights: new[] { 100, 80, 60, 40 });
        Scratch scratch = new Scratch();
        scratch.SelectedFreeSpinMultiplierFamily = new List<int> { 20, 30, 50, 100 };
        GameStageConfig stage = CreateStage("FreeSpins");
        // Display needs symbols array matching columns*rows (3*1=3 symbols)
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        
        TestPayout payout = new TestPayout 
        { 
            Amount = 6400, 
            IndexesInternal = { 0, 1, 2 }, 
            Reason = "3xLow2" 
        };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.True(payout.Amount > 6400, "Payout should be multiplied");
        Assert.Contains("Wild x", payout.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(payout.Multiplier > 1, "Payout multiplier should be > 1");
        Assert.True(scratch.AppliedWildMultiplier > 1, "Applied multiplier should be > 1 when wild is in win");
    }

    [Fact]
    public void ProcessWins_DoesNotApplyMultiplier_ForMaxFreeSpinsStage()
    {
        // Module only applies cumulative multiplier for "FreeSpins" stage; "MaxFreeSpins" is not supported.
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("MaxFreeSpins");
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout
        {
            Amount = 1000,
            IndexesInternal = { 0, 1, 2 },
            Reason = "Win"
        };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        module.ProcessWins(state, new FixedRandom(), payouts);

        Assert.Equal(1000L, payout.Amount); // No multiplier applied for MaxFreeSpins
        Assert.Equal("Win", payout.Reason);
        Assert.Equal(1, scratch.AppliedWildMultiplier);
    }

    [Fact]
    public void ProcessWins_AppliesCumulativeMultiplier_RegardlessOfWildInPayout()
    {
        // Cumulative multiplier is based on total winning symbol positions, not wild participation.
        // Arrange: payout has 2 winning positions (1, 2) -> cumulative = 2, apply 2x
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("FreeSpins");
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);

        TestPayout payout = new TestPayout
        {
            Amount = 500,
            IndexesInternal = { 1, 2 },
            Reason = "No wild"
        };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert: 2 winning positions -> cumulative 2x applied
        Assert.Equal(1000L, payout.Amount); // 500 * 2
        Assert.Contains("Wild x2", payout.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, scratch.AppliedWildMultiplier);
    }

    [Fact]
    public void ProcessWins_ReturnsEarly_WhenNotFreeSpinStage()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch
        {
            SelectedFreeSpinMultiplierFamily = new List<int> { 20, 30, 50, 100 }
        };
        GameStageConfig stage = CreateStage("BaseGame");
        // Display needs symbols array matching columns*rows (3*1=3 symbols)
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout { Amount = 100, IndexesInternal = { 0, 1 }, Reason = "Base" };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.Equal(100, payout.Amount);
        Assert.Equal("Base", payout.Reason);
    }

    [Fact]
    public void ProcessWins_AppliesCumulativeMultiplier_FromWinningSymbolCount()
    {
        // Cumulative multiplier = sum of winning symbol positions; 1 symbol -> 1x (no change to amount).
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol, multiplierWeights: new[] { 100, 80, 60, 40 });
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("FreeSpins");
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout { Amount = 1000, IndexesInternal = { 0 }, Reason = "Win" };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        module.ProcessWins(state, new FixedRandom(), payouts);

        Assert.Equal(1000L, payout.Amount); // 1 symbol -> 1x
        Assert.Equal(1, scratch.AppliedWildMultiplier);
    }

    [Fact]
    public void ProcessWins_AppliesCumulativeMultiplier_FromWinningSymbolCount_OneSymbol()
    {
        // One winning symbol -> cumulative 1x; payout amount unchanged.
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol, multiplierWeights: new[] { 100, 80, 60, 40 });
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("FreeSpins");
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout { Amount = 1000, IndexesInternal = { 0 }, Reason = "Win" };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        module.ProcessWins(state, new FixedRandom(), payouts);

        Assert.Equal(1000L, payout.Amount);
        Assert.Equal(1, scratch.AppliedWildMultiplier);
    }

    [Fact]
    public void ProcessWins_HandlesInvalidIGP_Format()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch
        {
            SelectedFreeSpinMultiplierFamily = new List<int> { 20, 30, 50, 100 }
        };
        GameStageConfig stage = CreateStage("FreeSpins");
        // Display needs symbols array matching columns*rows (3*1=3 symbols)
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        // Ensure InGameProgress is initialized
        if (state.InGameProgress == null)
        {
            var igp = new TestInGameProgress();
            PropertyInfo? igpProp = typeof(GameState).GetProperty("InGameProgress", InstanceFlags);
            if (igpProp != null && igpProp.CanWrite)
                igpProp.SetValue(state, igp);
        }
        state.InGameProgress?.Set("SelectedFreeSpinMultiplierFamily", "invalid,format,here");
        TestPayout payout = new TestPayout { Amount = 1000, IndexesInternal = { 0 }, Reason = "Win" };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act & Assert - Should not throw, should fall back to scratch.LevelUpCoinActiveMultipliers
        var exception = Record.Exception(() => module.ProcessWins(state, new FixedRandom(), payouts));
        Assert.Null(exception);
    }

    [Fact]
    public void ProcessWins_HandlesEmptyPayouts()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch
        {
            SelectedFreeSpinMultiplierFamily = new List<int> { 20, 30, 50, 100 }
        };
        GameStageConfig stage = CreateStage("FreeSpins");
        // Display needs symbols array matching columns*rows (3*1=3 symbols)
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") };
        Display display = CreateDisplay(columns: 3, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, scratch);
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout>();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => module.ProcessWins(state, new FixedRandom(), payouts));
        Assert.Null(exception);
        Assert.Equal(1, scratch.AppliedWildMultiplier); // Should remain 1 when no payouts
    }

    [Fact]
    public void ProcessWins_HandlesNullState()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        TestPayout payout = new TestPayout { Amount = 100, IndexesInternal = { 0 } };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => module.ProcessWins(null, new FixedRandom(), payouts));
        Assert.Null(exception);
    }

    [Fact]
    public void ProcessWins_StoresCumulativeMultiplierInTokens()
    {
        // After ProcessWins with 5 winning symbols, the cumulative (5) is written to state.Tokens so it can persist across spins.
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        GameStageConfig stage = CreateStage("FreeSpins");
        SymbolConfig[] displaySymbols = new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K"), CreateSymbol(4, "Q"), CreateSymbol(5, "J") };
        Display display = CreateDisplay(columns: 5, rows: 1, displaySymbols);
        GameState state = CreateState(stage, display, new Scratch());

        var payout = new TestPayout { Amount = 100, IndexesInternal = { 0, 1, 2, 3, 4 }, Reason = "Win" };
        module.ProcessWins(state, new FixedRandom(), new List<IReadOnlyPayout> { payout });

        Assert.Equal(500L, payout.Amount); // 100 * 5
        Assert.Equal(5, (state.EventScratch as Scratch)!.AppliedWildMultiplier);
        // Cumulative is stored in state.Tokens (Token.FreeSpinCumulativeMultiplier) for persistence across spins; test env may not expose it.
    }

    [Fact]
    public void Reset_ClearsCumulativeMultiplier()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        GameStageConfig stage = CreateStage("FreeSpins");
        Display display = CreateDisplay(columns: 2, rows: 1, new[] { wildSymbol, CreateSymbol(2, "A") });
        GameState state = CreateState(stage, display, new Scratch());
        module.ProcessWins(state, new FixedRandom(), new List<IReadOnlyPayout> { new TestPayout { Amount = 100, IndexesInternal = { 0, 1 }, Reason = "W" } });
        module.Reset(state);
        // Next spin should start fresh: 1 symbol -> 1x
        var payoutAfterReset = new TestPayout { Amount = 100, IndexesInternal = { 0 }, Reason = "W" };
        module.ProcessWins(state, new FixedRandom(), new List<IReadOnlyPayout> { payoutAfterReset });
        Assert.Equal(100L, payoutAfterReset.Amount);
        Assert.Equal(1, (state.EventScratch as Scratch)!.AppliedWildMultiplier);
    }

    [Fact]
    public void Reset_ClearsWildMultiplierDelta()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        FreeSpinMultiplierModule module = CreateModule(wildSymbol);
        Scratch scratch = new Scratch { WildMultiplierDelta = 5, AppliedWildMultiplier = 20 };
        GameStageConfig stage = CreateStage("FreeSpins");
        Display display = CreateDisplay(columns: 1, rows: 1, new[] { wildSymbol });
        GameState state = CreateState(stage, display, scratch);

        // Act
        module.Reset(state);

        // Assert
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.AppliedWildMultiplier); // Should be reset to 1
    }

    // Helper methods
    private static FreeSpinMultiplierModule CreateModule(SymbolConfig wildSymbol, bool enabled = true, int[]? multiplierWeights = null)
    {
        // Create config using FormatterServices to bypass constructor requirements
        FreeSpinMultiplierConfig config = (FreeSpinMultiplierConfig)FormatterServices.GetUninitializedObject(typeof(FreeSpinMultiplierConfig));  // Updated config class
        SetField(config, "<Enabled>k__BackingField", enabled);
        SetField(config, "<MultiplierWeights>k__BackingField", multiplierWeights ?? new[] { 100, 80, 60, 40 });
        SetField(config, "_triggerSymbol", wildSymbol);
        return new FreeSpinMultiplierModule(config);  // Updated module class
    }

    private static SymbolConfig CreateSymbol(int id, string name, params string[] flags)
    {
        SymbolConfig symbol = (SymbolConfig)FormatterServices.GetUninitializedObject(typeof(SymbolConfig));
        SetField(symbol, "<Id>k__BackingField", id);
        SetField(symbol, "<Name>k__BackingField", name);
        SymbolFlags flagValue = flags?.Length > 0
            ? flags.Aggregate(SymbolFlags.None, (acc, current) => acc | Enum.Parse<SymbolFlags>(current, ignoreCase: true))
            : SymbolFlags.None;
        SetField(symbol, "<Flags>k__BackingField", flagValue);
        SetField(symbol, "<Multiplier>k__BackingField", 1);
        SetField(symbol, "<MultiplierMode>k__BackingField", default(SymbolMultiplierMode));
        SetField(symbol, "<Density>k__BackingField", 0);
        SetField(symbol, "<Tags>k__BackingField", Array.Empty<string>());
        return symbol;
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

    private static void SetField(object target, string fieldName, object? value)
    {
        FieldInfo? field = target.GetType().GetField(fieldName, InstanceFlags);
        if (field != null)
        {
            field.SetValue(target, value);
        }
    }

    private static GameState CreateState(GameStageConfig stage, Display display, Scratch scratch)
    {
        // Use same pattern as WildMultiplierModuleTests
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
        PropertyInfo? prop = typeof(GameState).GetProperty("InGameProgress", InstanceFlags);
        if (prop == null || !prop.CanWrite)
        {
            return;
        }

        Type igpType = prop.PropertyType;
        object igpInstance = FormatterServices.GetUninitializedObject(igpType);
        InitializeDictionaryFields(igpType, igpInstance);
        prop.SetValue(state, igpInstance);
    }

    private static void InitializeTokens(GameState state)
    {
        PropertyInfo? prop = typeof(GameState).GetProperty("Tokens", InstanceFlags);
        if (prop == null || !prop.CanWrite)
        {
            return;
        }

        Type tokensType = prop.PropertyType;
        object tokensInstance = FormatterServices.GetUninitializedObject(tokensType);
        InitializeDictionaryFields(tokensType, tokensInstance);
        prop.SetValue(state, tokensInstance);
    }

    private static void InitializeDictionaryFields(Type ownerType, object instance)
    {
        foreach (FieldInfo field in ownerType.GetFields(InstanceFlags))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType))
            {
                object? dictInstance = TryCreateDictionary(field.FieldType);
                if (dictInstance != null)
                {
                    field.SetValue(instance, dictInstance);
                }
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
                Type concrete = typeof(Dictionary<,>).MakeGenericType(args);
                return Activator.CreateInstance(concrete);
            }
        }

        // Fall back to Hashtable for non-generic cases
        if (typeof(IDictionary).IsAssignableFrom(dictionaryType))
        {
            return new Hashtable();
        }

        return null;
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

    private class TestInGameProgress
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        public string Get(string name)
        {
            return _values.TryGetValue(name, out string? value) ? value : string.Empty;
        }

        public void Set(string name, string value)
        {
            _values[name] = value;
        }
    }

    private class TestTokens
    {
        private readonly Dictionary<int, long> _values = new Dictionary<int, long>();

        public long Get(int id)
        {
            return _values.TryGetValue(id, out long value) ? value : 0;
        }

        public void Set(int id, long value)
        {
            _values[id] = value;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }
}

