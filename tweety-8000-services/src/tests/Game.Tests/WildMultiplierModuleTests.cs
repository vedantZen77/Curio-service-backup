using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Anvil.Random;
using Xunit;

namespace Game.Tests;

public class WildMultiplierModuleTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void ProcessWins_IgnoresFeature_WhenDisabled()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 5, enabled: false));
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("BaseGame");
        Display display = CreateDisplay(columns: 3, rows: 1, new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") });
        GameState state = CreateState(stage, display, scratch);
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout>
        {
            new TestPayout { Amount = 100, IndexesInternal = { 0, 1 }, Reason = "Initial" }
        };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.Equal(100, payouts[0].Amount);
        Assert.Equal("Initial", payouts[0].Reason);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierDelta);
    }

    [Fact]
    public void ProcessWins_AppliesMultiplier_WhenWildParticipates()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        const int forcedMultiplier = 3;
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier));
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("BaseGame");
        Display display = CreateDisplay(columns: 5, rows: 1, new[]
        {
            wildSymbol,
            CreateSymbol(2, "A"),
            CreateSymbol(3, "K"),
            CreateSymbol(4, "Q"),
            CreateSymbol(5, "J")
        });
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = new TestPayout
        {
            Amount = 120,
            Multiplier = 1,
            IndexesInternal = { 0, 1, 2 },
            Reason = "Line win"
        };
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout> { payout };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.Equal(120L * forcedMultiplier, payout.Amount);
        Assert.Contains("Wild x3", payout.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(forcedMultiplier, payout.Multiplier);
        Assert.Equal(forcedMultiplier, scratch.CurrentWildMultiplier);
        Assert.Equal(forcedMultiplier - 1, scratch.WildMultiplierDelta);
        Assert.Equal(payouts.Count, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_DoesNotApply_WhenWildAbsentFromNewWins()
    {
        // Arrange
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 4));
        Scratch scratch = new Scratch { WildMultiplierProcessedPayoutCount = 0 };
        GameStageConfig stage = CreateStage("BaseGame");
        Display display = CreateDisplay(columns: 3, rows: 1, new[]
        {
            CreateSymbol(2, "A"),
            CreateSymbol(3, "K"),
            CreateSymbol(4, "Q")
        });
        GameState state = CreateState(stage, display, scratch);
        IReadOnlyList<IReadOnlyPayout> payouts = new List<IReadOnlyPayout>
        {
            new TestPayout { Amount = 250, IndexesInternal = { 0, 1, 2 }, Reason = "No wild" }
        };

        // Act
        module.ProcessWins(state, new FixedRandom(), payouts);

        // Assert
        Assert.Equal(250, payouts[0].Amount);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(payouts.Count, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_ReturnsEarly_WhenStageIsNotBaseGame()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 5));
        Scratch scratch = new Scratch();
        GameStageConfig stage = CreateStage("FreeSpins");
        Display display = CreateDisplay(3, 1, new[] { wildSymbol, CreateSymbol(2, "A"), CreateSymbol(3, "K") });
        GameState state = CreateState(stage, display, scratch);
        TestPayout payout = CreatePayout(90, 0, 1);

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(90, payout.Amount);
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(0, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_Returns_WhenPayoutsArgumentIsNull()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3));
        Scratch scratch = new Scratch { WildMultiplierDelta = 2 };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        SetStageMultiplier(state, 3);

        module.ProcessWins(state, new FixedRandom(), null);

        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(1, GetStageMultiplier(state));
    }

    [Fact]
    public void ProcessWins_Returns_WhenPayoutsCollectionIsEmpty()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3));
        Scratch scratch = new Scratch { WildMultiplierDelta = 2 };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        SetStageMultiplier(state, 3);

        module.ProcessWins(state, new FixedRandom(), Array.Empty<IReadOnlyPayout>());

        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(1, GetStageMultiplier(state));
    }

    [Fact]
    public void ProcessWins_Returns_WhenAllPayoutsAlreadyProcessed()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3));
        Scratch scratch = new Scratch { WildMultiplierProcessedPayoutCount = 1 };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        TestPayout payout = CreatePayout(50, 0);

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(50, payout.Amount);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_Returns_WhenNewPayoutsHaveNoWins()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3));
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        TestPayout payout = CreatePayout(0, 0);

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_Returns_WhenWildSymbolIsMissingFromConfig()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierConfig config = CreateConfig(wildSymbol, forcedMultiplier: 4);
        SetField(config, "_triggerSymbol", null);
        WildMultiplierModule module = new WildMultiplierModule(config);
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        TestPayout payout = CreatePayout(80, 0);

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(80, payout.Amount);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_Returns_WhenWildNotFoundOnDisplay()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3));
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(2, 1, new[] { CreateSymbol(2, "A"), CreateSymbol(3, "K") }), scratch);
        TestPayout payout = CreatePayout(90, 0);

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(90, payout.Amount);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_Returns_WhenMultiplierRollsOne()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 1));
        Scratch scratch = new Scratch();
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(2, 1, new[] { wildSymbol, CreateSymbol(2, "A") }), scratch);
        TestPayout payout = new TestPayout { Amount = 40, Reason = "Base", IndexesInternal = { 0 } };

        module.ProcessWins(state, new FixedRandom(), new[] { payout });

        Assert.Equal(40, payout.Amount);
        Assert.Equal("Base", payout.Reason);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_ClearsExistingMultiplier_WhenNoEligibleWins()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 4));
        Scratch scratch = new Scratch { WildMultiplierDelta = 2 };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(2, 1, new[] { CreateSymbol(2, "A"), CreateSymbol(3, "K") }), scratch);
        SetStageMultiplier(state, 3);

        module.ProcessWins(state, new FixedRandom(), new[] { CreatePayout(100, 0) });

        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(1, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(1, GetStageMultiplier(state));
    }

    [Fact]
    public void ProcessWins_AppliesMultiplier_OnlyToNewPayouts_DuringCascade()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        const int multiplier = 4;
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, multiplier));
        Scratch scratch = new Scratch { WildMultiplierProcessedPayoutCount = 1 };
        GameStageConfig stage = CreateStage("BaseGame");
        Display display = CreateDisplay(4, 1, new[] { CreateSymbol(2, "A"), wildSymbol, CreateSymbol(3, "Q"), CreateSymbol(4, "K") });
        GameState state = CreateState(stage, display, scratch);

        TestPayout existingPayout = new TestPayout { Amount = 50, IndexesInternal = { 0 }, Reason = "First" };
        TestPayout newPayout = new TestPayout { Amount = 75, IndexesInternal = { 1, 2 }, Reason = "Second" };
        IReadOnlyList<IReadOnlyPayout> payouts = new[] { existingPayout, newPayout };

        module.ProcessWins(state, new FixedRandom(), payouts);

        Assert.Equal(50, existingPayout.Amount);
        Assert.Equal(75L * multiplier, newPayout.Amount);
        Assert.Contains("Wild x4", newPayout.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(multiplier, scratch.CurrentWildMultiplier);
        Assert.Equal(payouts.Count, scratch.WildMultiplierProcessedPayoutCount);
    }

    [Fact]
    public void ProcessWins_ResetsMultiplier_WhenCascadeAddsNoEligibleWins()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        const int multiplier = 5;
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, multiplier));
        Scratch scratch = new Scratch { WildMultiplierProcessedPayoutCount = 1, WildMultiplierDelta = 3, CurrentWildMultiplier = 4 };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(3, 1, new[] { CreateSymbol(2, "A"), CreateSymbol(3, "K"), CreateSymbol(4, "Q") }), scratch);
        SetStageMultiplier(state, 4);

        TestPayout oldPayout = new TestPayout { Amount = 60, IndexesInternal = { 0 }, Reason = "First" };
        TestPayout newPayout = new TestPayout { Amount = 40, IndexesInternal = { 1 } };

        module.ProcessWins(state, new FixedRandom(), new[] { oldPayout, newPayout });

        Assert.Equal(60, oldPayout.Amount);
        Assert.Equal(40, newPayout.Amount);
        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(2, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(1, GetStageMultiplier(state));
    }

    [Fact]
    public void Reset_ClearsFeatureState_WhenEnabled()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierConfig config = CreateConfig(wildSymbol, forcedMultiplier: 3);
        WildMultiplierModule module = new WildMultiplierModule(config);
        Scratch scratch = new Scratch
        {
            WildMultiplierDelta = 2,
            CurrentWildMultiplier = 3,
            WildMultiplierProcessedPayoutCount = 5
        };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(2, 1, new[] { wildSymbol, CreateSymbol(2, "A") }), scratch);
        SetStageMultiplier(state, scratch.WildMultiplierDelta + 1);

        module.Reset(state);

        Assert.Equal(1, scratch.CurrentWildMultiplier);
        Assert.Equal(0, scratch.WildMultiplierDelta);
        Assert.Equal(0, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(1, GetStageMultiplier(state));
    }

    [Fact]
    public void Reset_DoesNothing_WhenFeatureDisabled()
    {
        SymbolConfig wildSymbol = CreateSymbol(1, "Wild", "Wild");
        WildMultiplierModule module = new WildMultiplierModule(CreateConfig(wildSymbol, forcedMultiplier: 3, enabled: false));
        Scratch scratch = new Scratch
        {
            WildMultiplierDelta = 2,
            CurrentWildMultiplier = 5,
            WildMultiplierProcessedPayoutCount = 7
        };
        GameState state = CreateState(CreateStage("BaseGame"), CreateDisplay(1, 1, new[] { wildSymbol }), scratch);
        SetStageMultiplier(state, 5);

        module.Reset(state);

        Assert.Equal(2, scratch.WildMultiplierDelta);
        Assert.Equal(5, scratch.CurrentWildMultiplier);
        Assert.Equal(7, scratch.WildMultiplierProcessedPayoutCount);
        Assert.Equal(5, GetStageMultiplier(state));
    }

    private static WildMultiplierConfig CreateConfig(SymbolConfig wildSymbol, int forcedMultiplier, bool enabled = true)
    {
        WildMultiplierConfig config = (WildMultiplierConfig)FormatterServices.GetUninitializedObject(typeof(WildMultiplierConfig));
        SetField(config, "_triggerSymbol", wildSymbol);
        SetField(config, "_multiplierSet", new WeightedSet<int>(new[] { forcedMultiplier }, new[] { 1u }));
        SetField(config, "<Enabled>k__BackingField", enabled);
        SetField(config, "<ApplyPerWinningLine>k__BackingField", false);
        SetField(config, "<ApplyDuringTumble>k__BackingField", false);
        return config;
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

    private static GameStageConfig CreateStage(string name)
    {
        GameStageConfig stage = (GameStageConfig)FormatterServices.GetUninitializedObject(typeof(GameStageConfig));
        SetField(stage, "<Name>k__BackingField", name);
        return stage;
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

        return state;
    }

    private static TestPayout CreatePayout(long amount, params int[] indexes)
    {
        var payout = new TestPayout { Amount = amount };
        payout.IndexesInternal.AddRange(indexes);
        return payout;
    }

    private static int GetStageMultiplier(GameState state)
    {
        object stages = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!.GetValue(state)!;
        object? groupState = stages.GetType().GetProperty("State", InstanceFlags)?.GetValue(stages);
        if (groupState == null)
        {
            return 1;
        }

        PropertyInfo? multiplierProperty = groupState.GetType().GetProperty("Multiplier", InstanceFlags);
        return multiplierProperty != null ? (int)multiplierProperty.GetValue(groupState)! : 1;
    }

    private static void SetStageMultiplier(GameState state, int multiplier)
    {
        int current = GetStageMultiplier(state);
        state.ModifyMultiplier(multiplier - current);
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

    private static void SetField(object target, string fieldName, object? value)
    {
        target.GetType().GetField(fieldName, InstanceFlags)!.SetValue(target, value);
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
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
}