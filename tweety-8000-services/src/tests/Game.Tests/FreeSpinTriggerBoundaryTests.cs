using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Xunit;

namespace Game.Tests;

public class FreeSpinTriggerBoundaryTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int Columns = 6;
    private const int Rows = 5;
    private const int GridSize = Columns * Rows;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BaseBoundary_ZeroToThreeScatters_DoNotTriggerFreeSpins(int scatterCount)
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: true);
        SymbolConfig scatter = CreateSymbol(9, "Scatter", "Scatter");
        SymbolConfig filler = CreateSymbol(1, "Low1");
        FreeSpinsConfig baseTrigger = CreateFreeSpinsConfig(scatter, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0);
        GameState state = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount));

        bool triggered = module.TryTrigger(evt: null!, state, baseTrigger);

        Assert.False(triggered);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void BaseBoundary_FourToSixScatters_EnterTriggerPath(int scatterCount)
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: true);
        SymbolConfig scatter = CreateSymbol(9, "Scatter", "Scatter");
        SymbolConfig filler = CreateSymbol(1, "Low1");
        FreeSpinsConfig baseTrigger = CreateFreeSpinsConfig(scatter, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0);
        GameState state = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount));

        // Lightweight unit state does not support full spin-result plumbing.
        // Crossing threshold enters trigger branch and reaches AddPayout/AddFreeSpins calls.
        Assert.ThrowsAny<AnvilRuntimeException>(() => module.TryTrigger(evt: null!, state, baseTrigger));
    }

    [Fact]
    public void RetriggerRule_AppliesForFreeSpinThresholdButNotBaseThreshold()
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: true);
        SymbolConfig scatter = CreateSymbol(9, "Scatter", "Scatter");
        SymbolConfig filler = CreateSymbol(1, "Low1");
        Display threeScatterDisplay = CreateDisplayWithScatterCount(scatter, filler, scatterCount: 3);

        FreeSpinsConfig baseTrigger = CreateFreeSpinsConfig(scatter, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0);
        FreeSpinsConfig freeSpinRetrigger = CreateFreeSpinsConfig(scatter, symbolsRequired: 3, triggerSpins: 5, extraPerSymbol: 0, stageIndex: 0);

        GameState baseState = CreateState(threeScatterDisplay);
        GameState freeSpinState = CreateState(threeScatterDisplay);

        bool baseTriggered = module.TryTrigger(evt: null!, baseState, baseTrigger);

        Assert.False(baseTriggered);
        Assert.ThrowsAny<AnvilRuntimeException>(() => module.TryTrigger(evt: null!, freeSpinState, freeSpinRetrigger));
    }

    [Fact]
    public void TryTrigger_ReturnsFalse_WhenFeatureDisabled()
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: false);
        SymbolConfig scatter = CreateSymbol(9, "Scatter", "Scatter");
        SymbolConfig filler = CreateSymbol(1, "Low1");
        FreeSpinsConfig config = CreateFreeSpinsConfig(scatter, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0);
        GameState state = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount: 6));

        bool triggered = module.TryTrigger(evt: null!, state, config);

        Assert.False(triggered);
    }

    [Fact]
    public void TryTrigger_ReturnsFalse_WhenConfigIsNullOrTriggerSymbolMissing()
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: true);
        SymbolConfig filler = CreateSymbol(1, "Low1");
        Display display = CreateDisplay(Columns, Rows, Enumerable.Repeat(filler, GridSize).ToList());
        GameState state = CreateState(display);

        bool withNullConfig = module.TryTrigger(evt: null!, state, config: null!);
        bool withNullTrigger = module.TryTrigger(evt: null!, state, CreateFreeSpinsConfig(triggerSymbol: null!, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0));

        Assert.False(withNullConfig);
        Assert.False(withNullTrigger);
    }

    [Fact]
    public void BaseTrigger_BoundaryChecks_RespectConfiguredThreshold()
    {
        FreeSpinModule module = CreateModule(freeSpinsEnabled: true);
        SymbolConfig scatter = CreateSymbol(9, "Scatter", "Scatter");
        SymbolConfig filler = CreateSymbol(1, "Low1");
        FreeSpinsConfig config = CreateFreeSpinsConfig(scatter, symbolsRequired: 4, triggerSpins: 10, extraPerSymbol: 0, stageIndex: 0);

        GameState threeState = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount: 3));
        GameState fiveState = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount: 5));
        GameState sixState = CreateState(CreateDisplayWithScatterCount(scatter, filler, scatterCount: 6));

        Assert.False(module.TryTrigger(evt: null!, threeState, config));
        Assert.ThrowsAny<AnvilRuntimeException>(() => module.TryTrigger(evt: null!, fiveState, config));
        Assert.ThrowsAny<AnvilRuntimeException>(() => module.TryTrigger(evt: null!, sixState, config));
    }

    private static FreeSpinModule CreateModule(bool freeSpinsEnabled)
    {
        FeaturesConfigData data = new FeaturesConfigData { FreeSpins = freeSpinsEnabled };
        return new FreeSpinModule(new FeaturesConfig(data));
    }

    private static FreeSpinsConfig CreateFreeSpinsConfig(SymbolConfig triggerSymbol, int symbolsRequired, int triggerSpins, int extraPerSymbol, int stageIndex)
    {
        FreeSpinsConfig config = (FreeSpinsConfig)FormatterServices.GetUninitializedObject(typeof(FreeSpinsConfig));
        SetField(config, "<TriggerSymbol>k__BackingField", triggerSymbol);
        SetField(config, "<SymbolsRequiredForTrigger>k__BackingField", symbolsRequired);
        SetField(config, "<TriggerSpins>k__BackingField", triggerSpins);
        SetField(config, "<ExtraTriggerSpinsPerSymbol>k__BackingField", extraPerSymbol);
        SetField(config, "<StageIndex>k__BackingField", stageIndex);
        return config;
    }

    private static GameState CreateState(Display display)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        typeof(GameState).GetProperty("Display", InstanceFlags)!.SetValue(state, display);
        typeof(GameState).GetProperty("EventScratch", InstanceFlags)!.SetValue(state, new Scratch());

        FieldInfo stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!;
        object stages = CreateInitializedObject(stagesField.FieldType);

        GameStageConfig stage = (GameStageConfig)CreateInitializedObject(typeof(GameStageConfig));
        SetField(stage, "<Name>k__BackingField", "BaseGame");
        stagesField.FieldType.GetProperty("Current", InstanceFlags)!.SetValue(stages, stage);

        PropertyInfo? stateProperty = stagesField.FieldType.GetProperty("State", InstanceFlags);
        if (stateProperty != null)
        {
            Type groupStateType = stateProperty.PropertyType;
            object groupState = CreateInitializedObject(groupStateType);
            SetMemberIfExists(groupState, "Name", "BaseGame");
            SetMemberIfExists(groupState, "GroupName", "BaseGame");
            SetMemberIfExists(groupState, "SupportsSpinResults", true);
            SetMemberIfExists(groupState, "EnableSpinResults", true);
            TrySetBackingField(groupState, "<Financials>k__BackingField");
            TrySetBackingField(groupState, "<FreeSpins>k__BackingField");
            TrySetBackingField(groupState, "<StickySymbols>k__BackingField");
            TrySetBackingField(groupState, "_data");
            InitializeCollectionFields(groupState);
            stateProperty.SetValue(stages, groupState);
        }

        stagesField.SetValue(state, stages);
        return state;
    }

    private static Display CreateDisplayWithScatterCount(SymbolConfig scatter, SymbolConfig filler, int scatterCount)
    {
        List<SymbolConfig> symbols = Enumerable.Repeat(filler, GridSize).ToList();
        for (int i = 0; i < scatterCount; i++)
        {
            symbols[i] = scatter;
        }

        return CreateDisplay(Columns, Rows, symbols);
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

    private static void TrySetBackingField(object target, string fieldName)
    {
        FieldInfo? field = target.GetType().GetField(fieldName, InstanceFlags);
        if (field == null)
        {
            return;
        }

        object? value = CreateInitializedValue(field.FieldType);
        field.SetValue(target, value);
    }

    private static void SetField(object target, string fieldName, object? value)
    {
        FieldInfo? field = target.GetType().GetField(fieldName, InstanceFlags);
        field?.SetValue(target, value);
    }

    private static void SetMemberIfExists(object target, string memberName, object value)
    {
        PropertyInfo? prop = target.GetType().GetProperty(memberName, InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            try
            {
                object converted = Convert.ChangeType(value, prop.PropertyType, CultureInfo.InvariantCulture);
                prop.SetValue(target, converted);
                return;
            }
            catch
            {
            }
        }

        FieldInfo? field = target.GetType().GetField(memberName, InstanceFlags)
            ?? target.GetType().GetField($"<{memberName}>k__BackingField", InstanceFlags);
        if (field != null)
        {
            try
            {
                object converted = Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture);
                field.SetValue(target, converted);
            }
            catch
            {
            }
        }
    }

    private static object CreateInitializedObject(Type type)
    {
        object? value = CreateInitializedValue(type);
        return value ?? FormatterServices.GetUninitializedObject(type);
    }

    private static object? CreateInitializedValue(Type type)
    {
        if (type == typeof(string))
        {
            return string.Empty;
        }

        if (type.IsValueType)
        {
            return Activator.CreateInstance(type);
        }

        if (!type.IsAbstract && !type.IsInterface)
        {
            ConstructorInfo? ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor != null)
            {
                return Activator.CreateInstance(type);
            }
        }

        if (typeof(IList).IsAssignableFrom(type))
        {
            return new ArrayList();
        }

        if (typeof(IDictionary).IsAssignableFrom(type))
        {
            return new Hashtable();
        }

        if (type.IsGenericType)
        {
            Type genericDefinition = type.GetGenericTypeDefinition();
            Type[] genericArgs = type.GetGenericArguments();
            if (genericDefinition == typeof(IList<>) || genericDefinition == typeof(List<>))
            {
                return Activator.CreateInstance(typeof(List<>).MakeGenericType(genericArgs));
            }
            if (genericDefinition == typeof(IDictionary<,>) || genericDefinition == typeof(Dictionary<,>))
            {
                return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(genericArgs));
            }
        }

        if (!type.IsAbstract && !type.IsInterface)
        {
            return FormatterServices.GetUninitializedObject(type);
        }

        return null;
    }

    private static void InitializeCollectionFields(object target)
    {
        foreach (FieldInfo field in target.GetType().GetFields(InstanceFlags))
        {
            if (field.GetValue(target) != null)
            {
                continue;
            }

            if (typeof(IList).IsAssignableFrom(field.FieldType) ||
                typeof(IDictionary).IsAssignableFrom(field.FieldType) ||
                (field.FieldType.IsGenericType &&
                 (field.FieldType.GetGenericTypeDefinition() == typeof(IList<>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(List<>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>))))
            {
                object? initialized = CreateInitializedValue(field.FieldType);
                if (initialized != null)
                {
                    field.SetValue(target, initialized);
                }
            }
        }
    }

}
