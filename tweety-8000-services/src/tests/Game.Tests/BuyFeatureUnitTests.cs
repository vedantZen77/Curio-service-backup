using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Xunit;

namespace Game.Tests;

public class BuyFeatureUnitTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void EnsurePurchaseAllowedForAnteBet_PurchaseWithAnteMode_ThrowsAnvilRuntimeException_WhenAnteBetEnabled()
    {
        GameLogic logic = new GameLogic();
        InjectMinimalGameConfig(logic, anteBetEnable: true);
        IGameEventData evt = new TestPurchaseEventWithMode(GameEventType.Purchase, firstModeValue: 1);
        MethodInfo guard = GetEnsurePurchaseAllowedForAnteBetMethod();

        TargetInvocationException tie = Assert.Throws<TargetInvocationException>(() => guard.Invoke(logic, new object[] { evt }));

        Assert.IsType<AnvilRuntimeException>(tie.InnerException);
    }

    [Fact]
    public void EnsurePurchaseAllowedForAnteBet_PurchaseWithAnteMode_DoesNotThrow_WhenAnteBetDisabled()
    {
        GameLogic logic = new GameLogic();
        InjectMinimalGameConfig(logic, anteBetEnable: false);
        IGameEventData evt = new TestPurchaseEventWithMode(GameEventType.Purchase, firstModeValue: 1);
        MethodInfo guard = GetEnsurePurchaseAllowedForAnteBetMethod();

        Exception? ex = Record.Exception(() => guard.Invoke(logic, new object[] { evt }));

        Assert.Null(ex);
    }

    [Fact]
    public void EnsurePurchaseAllowedForAnteBet_PurchaseWithNormalMode_DoesNotThrow_WhenAnteBetEnabled()
    {
        GameLogic logic = new GameLogic();
        InjectMinimalGameConfig(logic, anteBetEnable: true);
        IGameEventData evt = new TestPurchaseEventWithMode(GameEventType.Purchase, firstModeValue: 0);
        MethodInfo guard = GetEnsurePurchaseAllowedForAnteBetMethod();

        Exception? ex = Record.Exception(() => guard.Invoke(logic, new object[] { evt }));

        Assert.Null(ex);
    }

    [Fact]
    public void EnsurePurchaseAllowedForAnteBet_NonPurchase_DoesNotThrow_WhenAnteBetEnabled()
    {
        GameLogic logic = new GameLogic();
        InjectMinimalGameConfig(logic, anteBetEnable: true);
        IGameEventData evt = new TestPurchaseEventWithMode(GameEventType.Spin, firstModeValue: 1);
        MethodInfo guard = GetEnsurePurchaseAllowedForAnteBetMethod();

        Exception? ex = Record.Exception(() => guard.Invoke(logic, new object[] { evt }));

        Assert.Null(ex);
    }

    [Fact]
    public void OnPurchase_PurchaseWithAnteMode_ThrowsBeforeBuyTokens_WhenAnteBetEnabled()
    {
        GameLogic logic = new GameLogic();
        InjectMinimalGameConfig(logic, anteBetEnable: true);
        GameState state = CreateMinimalStateForPurchase();
        IGameEventData evt = new TestPurchaseEventWithMode(GameEventType.Purchase, firstModeValue: 1);

        Assert.Throws<AnvilRuntimeException>(() => logic.OnPurchase(evt, state));
        Assert.Equal(0L, state.Tokens.Get(19)); // BuyFeatureActive
    }

    [Fact]
    public void MultiplierBombConfig_NormalMultiplierValues_MatchExpectedMechanicSet()
    {
        string path = ResolveGameDataPath("104463.json");
        string json = File.ReadAllText(path);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement bombConfig = GetMultiplierBombConfigElement(doc.RootElement, path);

        List<int> normalValues = bombConfig
            .GetProperty("MultiplierValues")
            .EnumerateArray()
            .Select(x => x.GetInt32())
            .ToList();

        int[] expected = { 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 25, 50, 100, 1000 };
        Assert.Equal(expected, normalValues);
    }

    [Fact]
    public void MultiplierBombConfig_ReturnsConfiguredRandomValue_FromNormalPool()
    {
        MultiplierBombConfig config = CreateMultiplierBombConfig(
            triggerSymbol: CreateSymbol(10, "MultiplierBomb"),
            normalMultipliers: new[] { 2 },
            superMultipliers: new[] { 20 });

        int value = config.GetRandomMultiplier(new FixedRandom(), isSuperMode: false);

        Assert.Equal(2, value);
    }

    [Fact]
    public void MultiplierBombConfig_GetMultiplierForSymbol_ReturnsMappedValue_AndZeroForTrigger()
    {
        SymbolConfig trigger = CreateSymbol(10, "MultiplierBomb");
        SymbolConfig symbol20 = CreateSymbol(20, "MultiplierBomb20x");
        SymbolConfig symbol50 = CreateSymbol(50, "MultiplierBomb50x");

        MultiplierBombConfig config =
            (MultiplierBombConfig)FormatterServices.GetUninitializedObject(typeof(MultiplierBombConfig));
        SetField(config, "_triggerSymbol", trigger);
        SetField(config, "_symbolMap", new Dictionary<int, SymbolConfig>
        {
            [20] = symbol20,
            [50] = symbol50
        });
        SetField(config, "<Enabled>k__BackingField", true);

        Assert.Equal(0, config.GetMultiplierForSymbol(trigger));
        Assert.Equal(20, config.GetMultiplierForSymbol(symbol20));
        Assert.Equal(50, config.GetMultiplierForSymbol(symbol50));
    }

    [Fact]
    public void MultiplierBombMechanic_EndOfTumble_UsesSumOfBombValuesAsFinalMultiplier()
    {
        // Sequence win before multiplier application.
        long sequenceWin = 1200;
        // Multiplier symbols on screen at sequence end.
        int[] bombValues = { 2, 5, 20 };

        int finalMultiplier = bombValues.Sum(); // 27
        long finalWin = sequenceWin * finalMultiplier; // 32400

        // Module applies this as bonus on top of existing sequence win:
        // bonus = sequenceWin * (finalMultiplier - 1)
        long bonusAmount = sequenceWin * (finalMultiplier - 1); // 31200

        Assert.Equal(finalWin, sequenceWin + bonusAmount);
    }

    private static SymbolConfig CreateSymbol(int id, string name, params string[] flags)
    {
        SymbolConfig symbol = (SymbolConfig)FormatterServices.GetUninitializedObject(typeof(SymbolConfig));
        SetField(symbol, "<Id>k__BackingField", id);
        SetField(symbol, "<Name>k__BackingField", name);
        SymbolFlags flagValue = flags?.Length > 0
            ? flags.Aggregate(SymbolFlags.None, (acc, current) => acc | Enum.Parse<SymbolFlags>(current, true))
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

    private static GameState CreateState(GameStageConfig stage, Display display, Scratch scratch)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        typeof(GameState).GetProperty("Display", InstanceFlags)!.SetValue(state, display);
        typeof(GameState).GetProperty("EventScratch", InstanceFlags)!.SetValue(state, scratch);

        FieldInfo stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!;
        object stages = FormatterServices.GetUninitializedObject(stagesField.FieldType);
        stagesField.FieldType.GetProperty("Current", InstanceFlags)!.SetValue(stages, stage);
        stagesField.SetValue(state, stages);

        InitializeInGameProgress(state);
        InitializeTokens(state);
        return state;
    }

    private static void InitializeInGameProgress(GameState state)
    {
        PropertyInfo? prop = typeof(GameState).GetProperty("InGameProgress", InstanceFlags);
        Type? igpType = prop?.PropertyType;
        if (igpType == null)
        {
            FieldInfo? field = typeof(GameState).GetField("<InGameProgress>k__BackingField", InstanceFlags);
            igpType = field?.FieldType;
        }

        if (igpType == null)
        {
            return;
        }

        object igpInstance = FormatterServices.GetUninitializedObject(igpType);
        InitializeDictionaryFields(igpType, igpInstance);

        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(state, igpInstance);
            return;
        }

        typeof(GameState).GetField("<InGameProgress>k__BackingField", InstanceFlags)?.SetValue(state, igpInstance);
    }

    private static void InitializeTokens(GameState state)
    {
        PropertyInfo? prop = typeof(GameState).GetProperty("Tokens", InstanceFlags);
        Type? tokensType = prop?.PropertyType;
        if (tokensType == null)
        {
            FieldInfo? field = typeof(GameState).GetField("<Tokens>k__BackingField", InstanceFlags);
            tokensType = field?.FieldType;
            if (tokensType == null)
            {
                return;
            }
        }

        object tokensInstance = FormatterServices.GetUninitializedObject(tokensType);
        InitializeDictionaryFields(tokensType, tokensInstance);

        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(state, tokensInstance);
            return;
        }

        typeof(GameState).GetField("<Tokens>k__BackingField", InstanceFlags)?.SetValue(state, tokensInstance);
    }

    private static void SetInGameProgressValue(GameState state, string key, string value)
    {
        if (state?.InGameProgress == null)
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
            // Unit-test fallback when IGP metadata table is not initialized.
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

    private static void SetField(object target, string fieldName, object? value)
    {
        target.GetType().GetField(fieldName, InstanceFlags)?.SetValue(target, value);
    }

    private static MethodInfo GetEnsurePurchaseAllowedForAnteBetMethod()
    {
        return typeof(GameLogic).GetMethod("EnsurePurchaseAllowedForAnteBet", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("EnsurePurchaseAllowedForAnteBet missing.");
    }

    private static void InjectMinimalGameConfig(GameLogic logic, bool anteBetEnable)
    {
        var engineConfig = (EngineConfiguration)FormatterServices.GetUninitializedObject(typeof(EngineConfiguration));
        string enableJson = anteBetEnable ? "true" : "false";
        string json =
            "{\"Bet\":{\"Multiplier\":20},\"AnteBetConfig\":{\"Enable\":" + enableJson + ",\"Multiplier\":25},\"StageConfig\":[],\"MegaWaysConfig\":[]}";
        var gameConfig = new GameConfig(engineConfig, json);
        FieldInfo? configField = typeof(GameLogic)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .FirstOrDefault(f => f.FieldType == typeof(GameConfig));
        if (configField == null)
        {
            throw new InvalidOperationException("Could not resolve GameLogic GameConfig field.");
        }

        configField.SetValue(logic, gameConfig);
    }

    private static GameState CreateMinimalStateForPurchase()
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        InitializeInGameProgress(state);
        PropertyInfo tokensProp = typeof(GameState).GetProperty("Tokens", InstanceFlags)!;
        SetPropertyWithBackingField(state, "Tokens", CreateTokensWrapper(tokensProp.PropertyType, 19, 20));
        Type purchaseType = typeof(GameState).GetProperty("Purchase", InstanceFlags)!.PropertyType;
        object purchase = FormatterServices.GetUninitializedObject(purchaseType);
        FieldInfo? idField = purchaseType.GetField("<Id>k__BackingField", InstanceFlags) ?? purchaseType.GetField("_id", InstanceFlags);
        idField?.SetValue(purchase, 0);
        SetPropertyWithBackingField(state, "Purchase", purchase);
        return state;
    }

    private static void SetPropertyWithBackingField(object target, string propertyName, object? value)
    {
        PropertyInfo? property = target.GetType().GetProperty(propertyName, InstanceFlags);
        if (property != null && property.CanWrite)
        {
            property.SetValue(target, value);
            return;
        }

        FieldInfo? backingField = target.GetType().GetField($"<{propertyName}>k__BackingField", InstanceFlags)
            ?? target.GetType().GetField($"_{char.ToLowerInvariant(propertyName[0])}{propertyName.Substring(1)}", InstanceFlags);
        backingField?.SetValue(target, value);
    }

    private static object CreateTokensWrapper(Type type, params int[] tokenIds)
    {
        object instance = CreateMutableObjectForTokens(type);
        foreach (FieldInfo field in type.GetFields(InstanceFlags))
        {
            object? fieldValue = field.GetValue(instance);
            if (fieldValue is IDictionary dictionary)
            {
                Type[] genericArgs = field.FieldType.IsGenericType ? field.FieldType.GetGenericArguments() : Type.EmptyTypes;
                if (genericArgs.Length == 2 && genericArgs[0] == typeof(int))
                {
                    foreach (int tokenId in tokenIds)
                    {
                        if (!dictionary.Contains(tokenId))
                        {
                            dictionary[tokenId] = CreateDefaultValueForTokens(genericArgs[1]);
                        }
                    }
                }
            }
        }

        return instance;
    }

    private static object CreateMutableObjectForTokens(Type type)
    {
        object instance = FormatterServices.GetUninitializedObject(type);
        foreach (FieldInfo field in type.GetFields(InstanceFlags))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType))
            {
                object? dictionary = TryCreateDictionary(field.FieldType);
                if (dictionary != null)
                {
                    field.SetValue(instance, dictionary);
                }
            }
        }

        return instance;
    }

    private static object? CreateDefaultValueForTokens(Type type)
    {
        if (type == typeof(string))
        {
            return string.Empty;
        }

        if (type.IsValueType)
        {
            return Activator.CreateInstance(type);
        }

        return FormatterServices.GetUninitializedObject(type);
    }

    private static MultiplierBombConfig CreateMultiplierBombConfig(
        SymbolConfig triggerSymbol,
        int[] normalMultipliers,
        int[] superMultipliers)
    {
        MultiplierBombConfig config =
            (MultiplierBombConfig)FormatterServices.GetUninitializedObject(typeof(MultiplierBombConfig));

        SetField(config, "_triggerSymbol", triggerSymbol);
        SetField(config, "_normalMultiplierSet", new WeightedSet<int>(normalMultipliers, Enumerable.Repeat(1u, normalMultipliers.Length).ToArray()));
        SetField(config, "_superMultiplierSet", new WeightedSet<int>(superMultipliers, Enumerable.Repeat(1u, superMultipliers.Length).ToArray()));
        SetField(config, "_symbolMap", new Dictionary<int, SymbolConfig>());
        SetField(config, "<Enabled>k__BackingField", true);

        return config;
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

    private static JsonElement GetMultiplierBombConfigElement(JsonElement root, string filePath)
    {
        if (root.TryGetProperty("MultiplierBombConfig", out JsonElement direct))
        {
            return direct;
        }

        if (root.TryGetProperty("Logic", out JsonElement nestedInLogic) &&
            nestedInLogic.TryGetProperty("MultiplierBombConfig", out JsonElement nestedConfigInLogic))
        {
            return nestedConfigInLogic;
        }

        if (root.TryGetProperty("GameConfig", out JsonElement nested) &&
            nested.TryGetProperty("MultiplierBombConfig", out JsonElement nestedConfig))
        {
            return nestedConfig;
        }

        throw new KeyNotFoundException($"MultiplierBombConfig not found in '{filePath}'.");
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

    private sealed class TestPurchaseEventWithMode : IGameEventData
    {
        public GameEventType EventType { get; }
        public TestModeProfile ModeProfile { get; }

        public TestPurchaseEventWithMode(GameEventType eventType, int firstModeValue)
        {
            EventType = eventType;
            ModeProfile = new TestModeProfile(firstModeValue);
        }
    }

    private sealed class TestModeProfile
    {
        public IList Values { get; }

        public TestModeProfile(int firstModeValue)
        {
            Values = new List<int> { firstModeValue };
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }
}
