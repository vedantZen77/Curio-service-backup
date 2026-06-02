using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Configuration.Data;
using Anvil.GameLogic;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Xunit;

namespace Game.Tests;

public class AnteBetFeatureUnitTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void AnteBetAdjustment_IsAnteMode_ReturnsTrue_WhenModeProfileFirstValueIs1()
    {
        AnteBetAdjustment adj = CreateAdjustment(anteMultiplier: 25, betMultiplier: 20);

        bool isAnte = AnteBetAdjustment.IsAnteMode(new EventStub
        {
            EventType = GameEventType.Spin,
            ModeProfile = new ModeProfileStub(new List<int> { 1 })
        });

        Assert.True(isAnte);
    }

    [Fact]
    public void AnteBetAdjustment_IsAnteMode_ReturnsFalse_WhenModeProfileFirstValueIs0()
    {
        AnteBetAdjustment adj = CreateAdjustment(anteMultiplier: 25, betMultiplier: 20);

        bool isAnte = AnteBetAdjustment.IsAnteMode(new EventStub
        {
            EventType = GameEventType.Spin,
            ModeProfile = new ModeProfileStub(new List<int> { 0 })
        });

        Assert.False(isAnte);
    }

    [Fact]
    public void AnteBetAdjustment_ApplyToState_AnteOn_ScalesTotalWagerAndEventWagerKeepsBaseWager()
    {
        const long initialTotal = 1000;
        const long initialBase = 1000;
        const long initialEventWager = 1000;

        AnteBetAdjustment adj = CreateAdjustment(anteMultiplier: 25, betMultiplier: 20); // expected factor 1.25

        GameState state = CreateMinimalGameStateForAdjustment(
            stageName: "BaseGame",
            totalWager: initialTotal,
            baseWager: initialBase,
            eventWager: initialEventWager);

        adj.ApplyToState(state, isAnte: true);

        // On ante mode, TotalWager and EventWager scale by factor; BaseWager must remain unchanged.
        long scaledTotal = GetBetTotalWager(state);
        long scaledBase = GetBetBaseWager(state);
        long scaledEventWager = GetFinancialEventWager(state);

        Assert.Equal(1250, scaledTotal);
        Assert.Equal(1000, scaledBase);
        Assert.Equal(1250, scaledEventWager);
    }

    [Fact]
    public void AnteBetAdjustment_ApplyToState_AnteOff_SyncsBaseWagerToTotalWager_NoChargeScaling()
    {
        const long initialTotal = 1000;
        const long initialBase = 800; // deliberately different to validate sync
        const long initialEventWager = 900;

        AnteBetAdjustment adj = CreateAdjustment(anteMultiplier: 25, betMultiplier: 20);

        GameState state = CreateMinimalGameStateForAdjustment(
            stageName: "BaseGame",
            totalWager: initialTotal,
            baseWager: initialBase,
            eventWager: initialEventWager);

        adj.ApplyToState(state, isAnte: false);

        Assert.Equal(initialTotal, GetBetTotalWager(state));
        Assert.Equal(initialTotal, GetBetBaseWager(state));
        Assert.Equal(initialEventWager, GetFinancialEventWager(state)); // sync doesn't rescale EventWager
    }

    [Fact]
    public void GameLogic_OnEventStart_SetsAnteModeActive_AndScalesWager_WhenModeProfileIndicatesAnte()
    {
        AnteBetConfig anteConfig = CreateAnteBetConfig(enabled: true, multiplier: 25, anteReels: null, anteWeights: null, fsReels: null, fsWeights: null);
        BetData betConfig = new BetData { ProfileType = "Ways", Multiplier = 20 };
        AnteBetAdjustment adj = new AnteBetAdjustment(anteConfig, betConfig);

        // Build minimal GameLogic with only the fields OnEventStart touches.
        GameLogic logic = new GameLogic();
        SetPrivateField(logic, "_anteBetAdjustment", adj);
        SetPrivateField(logic, "_config", CreateGameConfigForAnte(anteConfig));

        // Prevent unrelated module calls from NRE'ing: they are reset each OnEventStart.
        SetPrivateField(logic, "StageConfigModule", null);
        SetPrivateField(logic, "MultiplierBombModule", CreateDisabledMultiplierBombModule());
        SetPrivateField(logic, "FreeSpinMultiplierModule", CreateDisabledFreeSpinMultiplierModule());
        SetPrivateField(logic, "WildMultiplierModule", CreateDisabledWildMultiplierModule());
        SetPrivateField(logic, "Max_waysModule", new Max_waysModule(Array.Empty<Max_waysConfigData>()));

        GameState state = CreateMinimalGameStateForAdjustment(
            stageName: "BaseGame",
            totalWager: 1000,
            baseWager: 1000,
            eventWager: 1000);

        IGameEventData evt = new EventStub
        {
            EventType = GameEventType.Spin,
            ModeProfile = new ModeProfileStub(new List<int> { 1 })
        };

        logic.OnEventStart(evt, state);

        Assert.Equal("1", state.InGameProgress.Get("AnteModeActive"));
        Assert.Equal(1250, GetBetTotalWager(state));
        Assert.Equal(1000, GetBetBaseWager(state));
    }

    private static AnteBetAdjustment CreateAdjustment(int anteMultiplier, int betMultiplier)
    {
        AnteBetConfig config = CreateAnteBetConfig(enabled: true, multiplier: anteMultiplier, anteReels: null, anteWeights: null, fsReels: null, fsWeights: null);
        BetData betConfig = new BetData { ProfileType = "Ways", Multiplier = betMultiplier };
        return new AnteBetAdjustment(config, betConfig);
    }

    private static AnteBetConfig CreateAnteBetConfig(
        bool enabled,
        int multiplier,
        string[]? anteReels,
        int[]? anteWeights,
        string[]? fsReels,
        int[]? fsWeights)
    {
        AnteBetConfigData data = new AnteBetConfigData
        {
            Enable = enabled,
            Multiplier = multiplier,
            AnteReelSetNames = anteReels ?? Array.Empty<string>(),
            AnteReelSetWeights = anteWeights ?? Array.Empty<int>(),
            AnteFreeSpinReelSetNames = fsReels ?? Array.Empty<string>(),
            AnteFreeSpinReelSetWeights = fsWeights ?? Array.Empty<int>()
        };
        return new AnteBetConfig(data);
    }

    private static object CreateGameConfigForAnte(AnteBetConfig anteConfig)
    {
        // We only need GameConfig.GetAnteBetConfig() to work; create an uninitialized instance and set the private field.
        object cfg = FormatterServices.GetUninitializedObject(typeof(Anvil.GameLogic.Config.GameConfig));
        SetPrivateField(cfg, "_anteBetConfig", anteConfig);
        return cfg;
    }

    private static GameState CreateMinimalGameStateForAdjustment(string stageName, long totalWager, long baseWager, long eventWager)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));

        // Stage container (used by OnEventStart: st.Stage.Name == "BaseGame").
        // GameState.Stage getter relies on the internal <Stages> backing field.
        FieldInfo? stagesField = typeof(GameState).GetField("<Stages>k__BackingField", InstanceFlags);
        if (stagesField != null)
        {
            object stages = FormatterServices.GetUninitializedObject(stagesField.FieldType);
            PropertyInfo? currentProp = stagesField.FieldType.GetProperty("Current", InstanceFlags);
            if (currentProp != null && currentProp.CanWrite)
            {
                object stage = FormatterServices.GetUninitializedObject(currentProp.PropertyType);
                SetPropertyOrBackingField(stage, "Name", stageName);
                currentProp.SetValue(stages, stage);
            }

            stagesField.SetValue(state, stages);
        }

        // Tokens + IGP needed for OnEventStart to Set("AnteModeActive") and Max_waysModule to reset DensityType.
        SetPropertyOrBackingField(state, "Tokens", CreateTokensFromGameDataJson());
        SetPropertyOrBackingField(state, "InGameProgress", CreateInGameProgressFromGameDataJson());

        SetPropertyOrBackingField(state, "EventScratch", new Scratch());

        // Runtime wager containers needed by AnteBetAdjustment reflection.
        SetBetRuntime(state, totalWager, baseWager);
        SetLastRealWagerRuntime(state, totalWager, baseWager);
        SetFinancialsRuntime(state, eventWager);

        // Ensure Density token exists for Max_waysModule.ClearTransientTokenValues
        state.Tokens.Set(Token.DensityType, 0L);

        return state;
    }

    private static void SetBetRuntime(GameState state, long totalWager, long baseWager)
    {
        Type betType = typeof(GameState).GetProperty("Bet", InstanceFlags)!.PropertyType;
        object bet = FormatterServices.GetUninitializedObject(betType);

        FieldInfo? dataField = betType.GetField("_data", InstanceFlags);
        if (dataField != null)
        {
            object betData = FormatterServices.GetUninitializedObject(dataField.FieldType);
            SetMemberLong(betData, "TotalWager", totalWager);
            SetMemberLong(betData, "BaseWager", baseWager);
            dataField.SetValue(bet, betData);
        }
        else
        {
            SetMemberLong(bet, "TotalWager", totalWager);
            SetMemberLong(bet, "BaseWager", baseWager);
        }

        SetPropertyOrBackingField(state, "Bet", bet);
    }

    private static void SetLastRealWagerRuntime(GameState state, long totalWager, long baseWager)
    {
        FieldInfo? stField = typeof(GameState).GetField("_st", InstanceFlags);
        if (stField == null)
        {
            // If the internal field name differs, best effort: skip (tests may still pass for token-only behavior).
            return;
        }

        object st = FormatterServices.GetUninitializedObject(stField.FieldType);
        stField.SetValue(state, st);

        PropertyInfo? lastRealProp = st.GetType().GetProperty("LastRealWager", InstanceFlags);
        if (lastRealProp != null)
        {
            object lastRealWager = FormatterServices.GetUninitializedObject(lastRealProp.PropertyType);
            FieldInfo? dataField = lastRealWager.GetType().GetField("_data", InstanceFlags);
            if (dataField != null)
            {
                object data = FormatterServices.GetUninitializedObject(dataField.FieldType);
                SetMemberLong(data, "TotalWager", totalWager);
                SetMemberLong(data, "BaseWager", baseWager);
                dataField.SetValue(lastRealWager, data);
            }
            else
            {
                SetMemberLong(lastRealWager, "TotalWager", totalWager);
                SetMemberLong(lastRealWager, "BaseWager", baseWager);
            }

            lastRealProp.SetValue(st, lastRealWager);
            return;
        }

        // Fallback: if there is a field called LastRealWager.
        FieldInfo? lastRealField = st.GetType().GetField("LastRealWager", InstanceFlags);
        if (lastRealField != null)
        {
            object lastRealWager = FormatterServices.GetUninitializedObject(lastRealField.FieldType);
            FieldInfo? dataField = lastRealWager.GetType().GetField("_data", InstanceFlags);
            if (dataField != null)
            {
                object data = FormatterServices.GetUninitializedObject(dataField.FieldType);
                SetMemberLong(data, "TotalWager", totalWager);
                SetMemberLong(data, "BaseWager", baseWager);
                dataField.SetValue(lastRealWager, data);
            }
            else
            {
                SetMemberLong(lastRealWager, "TotalWager", totalWager);
                SetMemberLong(lastRealWager, "BaseWager", baseWager);
            }

            lastRealField.SetValue(st, lastRealWager);
        }
    }

    private static void SetFinancialsRuntime(GameState state, long eventWager)
    {
        Type finType = typeof(GameState).GetProperty("Financials", InstanceFlags)!.PropertyType;
        object fin = FormatterServices.GetUninitializedObject(finType);

        FieldInfo? dataField = finType.GetField("_data", InstanceFlags);
        if (dataField != null)
        {
            object finData = FormatterServices.GetUninitializedObject(dataField.FieldType);
            SetMemberLong(finData, "EventWager", eventWager);
            dataField.SetValue(fin, finData);
        }
        else
        {
            SetMemberLong(fin, "EventWager", eventWager);
        }

        SetPropertyOrBackingField(state, "Financials", fin);
    }

    private static long GetBetTotalWager(GameState state)
    {
        object bet = GetPropertyValue(state, "Bet");
        object data = GetFieldValue(bet, "_data") ?? bet;
        return GetMemberLong(data, "TotalWager");
    }

    private static long GetBetBaseWager(GameState state)
    {
        object bet = GetPropertyValue(state, "Bet");
        object data = GetFieldValue(bet, "_data") ?? bet;
        return GetMemberLong(data, "BaseWager");
    }

    private static long GetFinancialEventWager(GameState state)
    {
        object fin = GetPropertyValue(state, "Financials");
        object data = GetFieldValue(fin, "_data") ?? fin;
        return GetMemberLong(data, "EventWager");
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

    private static void SetPropertyOrBackingField(object target, string memberName, object? value)
    {
        PropertyInfo? prop = target.GetType().GetProperty(memberName, InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, value);
            return;
        }

        FieldInfo? backing = target.GetType().GetField($"<{memberName}>k__BackingField", InstanceFlags);
        if (backing != null)
        {
            backing.SetValue(target, value);
            return;
        }

        FieldInfo? field = target.GetType().GetField($"_{char.ToLowerInvariant(memberName[0])}{memberName[1..]}", InstanceFlags);
        field?.SetValue(target, value);
    }

    private static void SetPrivateField(object target, string fieldName, object? value)
    {
        Type t = target.GetType();
        FieldInfo? field = t.GetField(fieldName, InstanceFlags);
        if (field == null)
        {
            // Support auto-property backing field notation if needed.
            field = t.GetFields(InstanceFlags).FirstOrDefault(f => f.Name.EndsWith(fieldName, StringComparison.Ordinal));
        }

        field?.SetValue(target, value);
    }

    private static object GetPropertyValue(object target, string propertyName)
    {
        PropertyInfo? prop = target.GetType().GetProperty(propertyName, InstanceFlags);
        return prop?.GetValue(target);
    }

    private static object? GetFieldValue(object target, string fieldName)
    {
        FieldInfo? field = target.GetType().GetField(fieldName, InstanceFlags);
        return field?.GetValue(target);
    }

    private static long GetMemberLong(object target, string memberName)
    {
        if (target == null) return 0;
        object? value = GetPropertyValueOrFieldValue(target, memberName);
        return value == null ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static object? GetPropertyValueOrFieldValue(object target, string memberName)
    {
        PropertyInfo? prop = target.GetType().GetProperty(memberName, InstanceFlags);
        if (prop != null)
        {
            return prop.GetValue(target);
        }
        FieldInfo? field = target.GetType().GetField(memberName, InstanceFlags);
        return field?.GetValue(target);
    }

    private static void SetMemberLong(object target, string memberName, long value)
    {
        if (target == null) return;
        PropertyInfo? prop = target.GetType().GetProperty(memberName, InstanceFlags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, value);
            return;
        }
        FieldInfo? field = target.GetType().GetField(memberName, InstanceFlags);
        field?.SetValue(target, value);
    }

    private static object CreateDisabledMultiplierBombModule()
    {
        object module = FormatterServices.GetUninitializedObject(typeof(MultiplierBombModule));
        object cfg = FormatterServices.GetUninitializedObject(typeof(MultiplierBombConfig));
        SetPrivateField(cfg, "<Enabled>k__BackingField", false);
        SetPrivateField(module, "_config", cfg);
        return module;
    }

    private static object CreateDisabledFreeSpinMultiplierModule()
    {
        object module = FormatterServices.GetUninitializedObject(typeof(FreeSpinMultiplierModule));
        object cfg = FormatterServices.GetUninitializedObject(typeof(FreeSpinMultiplierConfig));
        SetPrivateField(cfg, "<Enabled>k__BackingField", false);
        SetPrivateField(module, "_config", cfg);
        return module;
    }

    private static object CreateDisabledWildMultiplierModule()
    {
        object module = FormatterServices.GetUninitializedObject(typeof(WildMultiplierModule));
        object cfg = FormatterServices.GetUninitializedObject(typeof(WildMultiplierConfig));
        SetPrivateField(cfg, "<Enabled>k__BackingField", false);
        SetPrivateField(module, "_config", cfg);
        return module;
    }

    private sealed class EventStub : IGameEventData
    {
        public GameEventType EventType { get; set; }
        public object ModeProfile { get; set; }
    }

    private sealed class ModeProfileStub
    {
        public ModeProfileStub(IList<int> values) => Values = values;
        public IList<int> Values { get; }
    }
}

