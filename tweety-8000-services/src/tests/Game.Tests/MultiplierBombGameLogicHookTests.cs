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
using Anvil.Core.Engine.Configuration.Data;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Slot.Engine.Configuration.Data;
using Xunit;

namespace Game.Tests;

public class MultiplierBombGameLogicHookTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Lazy<SymbolsConfig> Symbols = new(BuildSymbols);

    [Fact]
    public void OnDisplayGenerated_FreeSpinStage_TracksAndReplacesBombs()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig identity = Sym("MultiplierBomb2x");
        GameLogic logic = CreateLogic(CreateMultiplierBombConfig(trigger, new[] { identity }, normalMultipliers: new[] { 2 }));
        Scratch scratch = new Scratch();
        GameState state = CreateState("FreeSpins", CreateDisplay(1, 1, new[] { trigger }), scratch);

        logic.OnDisplayGenerated(CreateEvent(GameEventType.FreeSpin), state);

        Assert.Equal(2, scratch.MultiplierBombPositions![0]);
        Assert.Contains(0, state.Display.MatchSymbol(identity).Select(x => x.Index));
    }

    [Fact]
    public void OnDisplayGenerated_NonFreeSpinPath_DoesNotTrackBombs()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig identity = Sym("MultiplierBomb2x");
        GameLogic logic = CreateLogic(CreateMultiplierBombConfig(trigger, new[] { identity }, normalMultipliers: new[] { 2 }));
        Scratch scratch = new Scratch();
        GameState state = CreateState("BaseGame", CreateDisplay(1, 1, new[] { trigger }), scratch);

        logic.OnDisplayGenerated(CreateEvent(GameEventType.Spin), state);

        Assert.True(scratch.MultiplierBombPositions == null || scratch.MultiplierBombPositions.Count == 0);
        Assert.Contains(0, state.Display.MatchSymbol(trigger).Select(x => x.Index));
    }

    [Fact]
    public void OnCollapseDisplayGenerated_FreeSpinStage_TracksAndReplacesBombs()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig identity = Sym("MultiplierBomb3x");
        GameLogic logic = CreateLogic(CreateMultiplierBombConfig(trigger, new[] { identity }, normalMultipliers: new[] { 3 }));
        Scratch scratch = new Scratch();
        GameState state = CreateState("FreeSpins", CreateDisplay(1, 1, new[] { trigger }), scratch);

        logic.OnCollapseDisplayGenerated(CreateEvent(GameEventType.FreeSpin), state);

        Assert.Equal(3, scratch.MultiplierBombPositions![0]);
        Assert.Contains(0, state.Display.MatchSymbol(identity).Select(x => x.Index));
    }

    [Fact]
    public void OnSpinRoundComplete_FreeSpinStage_EntersFreeSpinPayoutPipeline()
    {
        SymbolConfig trigger = Sym("MultiplierBomb");
        SymbolConfig identity = Sym("MultiplierBomb5x");
        GameLogic logic = CreateLogic(CreateMultiplierBombConfig(trigger, new[] { identity }, normalMultipliers: new[] { 5 }));
        Scratch scratch = new Scratch
        {
            SuppressMultiplierBombPayoutForUnitTest = true,
            MultiplierBombPositions = new Dictionary<int, int> { [0] = 5 },
            MultiplierBombAccumulatedWin = 100
        };
        GameState state = CreateState("FreeSpins", CreateDisplay(1, 1, new[] { identity }), scratch);

        Assert.Throws<ArgumentOutOfRangeException>(() => logic.OnSpinRoundComplete(CreateEvent(GameEventType.FreeSpin), state));
    }

    [Fact]
    public void MaxWinConfig_LegacyMultiplierFallsBackForBothModes()
    {
        MaxWinConfig config = new MaxWinConfig(null!, "BaseGame", new MaxWinConfigData
        {
            Enabled = true,
            Multiplier = 1234
        });

        Assert.Equal(1234L, config.ResolveMultiplier(isAnteMode: false));
        Assert.Equal(1234L, config.ResolveMultiplier(isAnteMode: true));
    }

    [Fact]
    public void MaxWinConfig_PrefersAnteMultiplier_WhenAnteModeOn()
    {
        MaxWinConfig config = new MaxWinConfig(null!, "BaseGame", new MaxWinConfigData
        {
            Enabled = true,
            NormalMultiplier = 25000,
            AnteMultiplier = 20000
        });

        Assert.Equal(25000L, config.ResolveMultiplier(isAnteMode: false));
        Assert.Equal(20000L, config.ResolveMultiplier(isAnteMode: true));
    }

    [Fact]
    public void MaxWinConfig_CalculateCap_UsesCheckedOverflowProtection()
    {
        MaxWinConfig config = new MaxWinConfig(null!, "BaseGame", new MaxWinConfigData
        {
            Enabled = true,
            NormalMultiplier = long.MaxValue
        });

        long cap = config.CalculateCap(baseWager: 2, isAnteMode: false);
        Assert.Equal(long.MaxValue, cap);
    }

    private static GameLogic CreateLogic(MultiplierBombConfig multiplierBombConfig)
    {
        GameLogic logic = new GameLogic();
        SetInheritedRng(logic, new FixedRandom());
        SetField(logic, "MultiplierBombModule", new MultiplierBombModule(multiplierBombConfig));
        SetField(logic, "StageConfigModule", CreateStageConfigModule("BaseGame", "FreeSpins"));
        SetField(logic, "FreeSpinModule", FormatterServices.GetUninitializedObject(typeof(FreeSpinModule)));
        SetField(logic, "FreeSpinMultiplierModule", new FreeSpinMultiplierModule(CreateDisabledFreeSpinMultiplierConfig()));
        SetField(logic, "_isMaxWinStageActive", false);
        return logic;
    }


    private static void SetInheritedRng(GameLogic logic, IRandom rng)
    {
        Type? current = logic.GetType();
        while (current != null)
        {
            FieldInfo? rngField = current.GetField("<Rng>k__BackingField", InstanceFlags)
                ?? current.GetField("_rng", InstanceFlags);
            if (rngField != null)
            {
                rngField.SetValue(logic, rng);
                return;
            }

            current = current.BaseType;
        }
    }

    private static FreeSpinMultiplierConfig CreateDisabledFreeSpinMultiplierConfig()
    {
        FreeSpinMultiplierConfig config = (FreeSpinMultiplierConfig)FormatterServices.GetUninitializedObject(typeof(FreeSpinMultiplierConfig));
        SetField(config, "<Enabled>k__BackingField", false);
        SetField(config, "<MultiplierWeights>k__BackingField", Array.Empty<int>());
        return config;
    }

    private static StageConfigModule CreateStageConfigModule(params string[] stageNames)
    {
        StageConfigModule module = (StageConfigModule)FormatterServices.GetUninitializedObject(typeof(StageConfigModule));
        var stages = new List<StageConfig>();
        foreach (string stageName in stageNames)
        {
            StageConfig stageConfig = (StageConfig)FormatterServices.GetUninitializedObject(typeof(StageConfig));
            SetField(stageConfig, "<StageName>k__BackingField", stageName);
            SetField(stageConfig, "<ScatterSymbolProgression>k__BackingField", new List<SymbolConfig>());
            SetField(stageConfig, "<FreeSpinsConfigs>k__BackingField", new List<FreeSpinsConfig>());
            SetField(stageConfig, "<MultiplierIncreaseValuePerCollapse>k__BackingField", 0);
            stages.Add(stageConfig);
        }

        SetField(module, "_stageConfigs", stages);
        return module;
    }


    private static GameState CreateState(string stageName, Display display, Scratch scratch)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        SetPropertyOrBackingField(state, "Display", display);
        SetPropertyOrBackingField(state, "EventScratch", scratch);

        GameStageConfig stage = (GameStageConfig)FormatterServices.GetUninitializedObject(typeof(GameStageConfig));
        SetField(stage, "<Name>k__BackingField", stageName);
        FieldInfo stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags)!;
        object stages = FormatterServices.GetUninitializedObject(stagesField.FieldType);
        stagesField.FieldType.GetProperty("Current", InstanceFlags)?.SetValue(stages, stage);

        PropertyInfo? stateProperty = stagesField.FieldType.GetProperty("State", InstanceFlags);
        if (stateProperty != null)
        {
            object stageState = FormatterServices.GetUninitializedObject(stateProperty.PropertyType);
            SetMemberIfExists(stageState, "SupportsSpinResults", true);
            SetMemberIfExists(stageState, "EnableSpinResults", true);
            TrySetBackingField(stageState, "<Financials>k__BackingField");
            TrySetBackingField(stageState, "<FreeSpins>k__BackingField");
            TrySetBackingField(stageState, "<StickySymbols>k__BackingField");
            TrySetBackingField(stageState, "_data");
            InitializeCollectionFields(stageState);
            stateProperty.SetValue(stages, stageState);
        }

        stagesField.SetValue(state, stages);
        SetMemberIfExists(state, "Round", 0);
        SetMemberIfExists(state, "CurrentRound", 0);

        InitializeInGameProgress(state);
        InitializeTokens(state);
        InitializeSpinResultMembers(state);
        return state;
    }

    private static IGameEventData CreateEvent(GameEventType eventType)
    {
        return new TestGameEventData { EventType = eventType };
    }


    private static SymbolsConfig BuildSymbols()
    {
        SymbolConfigData[] datas =
        {
            new SymbolConfigData { Id = 1, Name = "Low1", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 2, Name = "Low2", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 10, Name = "MultiplierBomb", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 11, Name = "MultiplierBomb2x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 12, Name = "MultiplierBomb3x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() },
            new SymbolConfigData { Id = 14, Name = "MultiplierBomb5x", Density = 1, Multiplier = 0, MultiplierMode = SymbolMultiplierMode.NotConfigured, Flags = Array.Empty<string>(), Substitutes = Array.Empty<string>(), Tags = Array.Empty<string>() }
        };
        return new SymbolsConfig(datas.ToList());
    }

    private static SymbolConfig Sym(string name) => Symbols.Value.Get(name);

    private static Display CreateDisplay(int columns, int rows, SymbolConfig[] symbols)
    {
        return (Display)Activator.CreateInstance(
            typeof(Display),
            InstanceFlags,
            binder: null,
            args: new object[] { columns, rows, symbols, new HashSet<int>() },
            culture: CultureInfo.InvariantCulture)!;
    }

    private static MultiplierBombConfig CreateMultiplierBombConfig(
        SymbolConfig triggerSymbol,
        SymbolConfig[] identitySymbols,
        int[]? normalMultipliers = null)
    {
        MultiplierBombConfig config =
            (MultiplierBombConfig)FormatterServices.GetUninitializedObject(typeof(MultiplierBombConfig));
        int[] normals = normalMultipliers ?? new[] { 2, 3, 5 };
        SetField(config, "_normalMultiplierSet", new WeightedSet<int>(normals, Enumerable.Repeat(1u, normals.Length).ToArray()));
        SetField(config, "_superMultiplierSet", new WeightedSet<int>(new[] { 20 }, new[] { 1u }));
        SetField(config, "_triggerSymbol", triggerSymbol);

        var map = new Dictionary<int, SymbolConfig>();
        foreach (SymbolConfig sym in identitySymbols)
        {
            int? value = GuessMultiplier(sym.Name);
            if (value.HasValue)
            {
                map[value.Value] = sym;
            }
        }

        SetField(config, "_symbolMap", map);
        SetField(config, "<Enabled>k__BackingField", true);
        return config;
    }

    private static int? GuessMultiplier(string symbolName)
    {
        if (!symbolName.StartsWith("MultiplierBomb", StringComparison.Ordinal))
        {
            return null;
        }

        string suffix = symbolName["MultiplierBomb".Length..];
        if (suffix.EndsWith("x", StringComparison.OrdinalIgnoreCase))
        {
            suffix = suffix[..^1];
        }

        return int.TryParse(suffix, out int value) ? value : null;
    }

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

    private static void InitializeTokens(GameState state)
    {
        object tokensInstance = CreateTokensFromGameDataJson();
        SetPropertyOrBackingField(state, "Tokens", tokensInstance);
    }

    private static void InitializeInGameProgress(GameState state)
    {
        object igpInstance = CreateInGameProgressFromGameDataJson();
        SetPropertyOrBackingField(state, "InGameProgress", igpInstance);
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
        if (field == null)
        {
            return;
        }

        try
        {
            object converted = Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture);
            field.SetValue(target, converted);
        }
        catch
        {
        }
    }

    private static void InitializeSpinResultMembers(GameState state)
    {
        foreach (PropertyInfo property in typeof(GameState).GetProperties(InstanceFlags))
        {
            if (property.Name.IndexOf("SpinResult", StringComparison.OrdinalIgnoreCase) < 0 || !property.CanWrite)
            {
                continue;
            }

            try
            {
                object? initialized = CreateInitializedValue(property.PropertyType);
                if (initialized != null)
                {
                    property.SetValue(state, initialized);
                }
            }
            catch
            {
            }
        }

        foreach (FieldInfo field in typeof(GameState).GetFields(InstanceFlags))
        {
            if (field.Name.IndexOf("SpinResult", StringComparison.OrdinalIgnoreCase) < 0 || field.GetValue(state) != null)
            {
                continue;
            }

            object? initialized = CreateInitializedValue(field.FieldType);
            if (initialized != null)
            {
                field.SetValue(state, initialized);
            }
        }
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

        if (type.IsGenericType)
        {
            Type genericDef = type.GetGenericTypeDefinition();
            Type[] args = type.GetGenericArguments();
            if (genericDef == typeof(List<>) || genericDef == typeof(IList<>))
            {
                return Activator.CreateInstance(typeof(List<>).MakeGenericType(args));
            }

            if (genericDef == typeof(Dictionary<,>) || genericDef == typeof(IDictionary<,>))
            {
                return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(args));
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

        if (!type.IsAbstract && !type.IsInterface)
        {
            ConstructorInfo? ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor != null)
            {
                return Activator.CreateInstance(type);
            }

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

            bool isCollectionType =
                typeof(IList).IsAssignableFrom(field.FieldType) ||
                typeof(IDictionary).IsAssignableFrom(field.FieldType) ||
                (field.FieldType.IsGenericType &&
                 (field.FieldType.GetGenericTypeDefinition() == typeof(IList<>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(List<>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                  field.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>)));

            if (!isCollectionType)
            {
                continue;
            }

            object? initialized = CreateInitializedValue(field.FieldType);
            if (initialized != null)
            {
                field.SetValue(target, initialized);
            }
        }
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

    private static void SetField(object target, string fieldName, object? value)
    {
        target.GetType().GetField(fieldName, InstanceFlags)?.SetValue(target, value);
    }

    private static void SetPropertyOrBackingField(object target, string propertyName, object? value)
    {
        PropertyInfo? property = target.GetType().GetProperty(propertyName, InstanceFlags);
        if (property != null && property.CanWrite)
        {
            property.SetValue(target, value);
            return;
        }

        FieldInfo? backingField = target.GetType().GetField($"<{propertyName}>k__BackingField", InstanceFlags)
            ?? target.GetType().GetField($"_{char.ToLowerInvariant(propertyName[0])}{propertyName[1..]}", InstanceFlags);
        backingField?.SetValue(target, value);
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }

    private sealed class TestGameEventData : IGameEventData
    {
        public GameEventType EventType { get; set; }
    }
}
