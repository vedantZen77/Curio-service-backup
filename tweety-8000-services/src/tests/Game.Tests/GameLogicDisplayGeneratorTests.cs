using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.GameLogic;
using Anvil.Random;
using Anvil.Slot.Engine;
using Xunit;

namespace Game.Tests;

public class GameLogicDisplayGeneratorTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void TryGetDisplayNameFromTestData_ReturnsDisplayName_FromDisplaySection()
    {
        GameState state = CreateStateWithTestData(new TestDataSection(new Dictionary<(string, string), string>
        {
            [("Display", "name")] = "ReelSet8"
        }));

        (bool success, string name) = InvokeTryGetDisplayNameFromTestData(state);

        Assert.True(success);
        Assert.Equal("ReelSet8", name);
    }

    [Fact]
    public void TryGetDisplayNameFromTestData_ReturnsReelSet_WhenSeedKeyExists()
    {
        GameState state = CreateStateWithTestData(new TestDataSection(new Dictionary<(string, string), string>
        {
            [("ReelSet9", "seed")] = "1,2,3"
        }));

        (bool success, string name) = InvokeTryGetDisplayNameFromTestData(state);

        Assert.True(success);
        Assert.Equal("ReelSet9", name);
    }

    [Fact]
    public void TryGetDisplayNameFromTestData_ReturnsFalse_WhenNoSupportedKeys()
    {
        GameState state = CreateStateWithTestData(new TestDataSection(new Dictionary<(string, string), string>()));

        (bool success, string name) = InvokeTryGetDisplayNameFromTestData(state);

        Assert.False(success);
        Assert.Null(name);
    }

    [Fact]
    public void OnPurchase_SetsBuyFeatureTokens_AndStoresSelectedReelSet()
    {
        GameLogic logic = CreateLogicWithRandom();
        GameState state = CreateStateWithPurchase(purchaseId: 1);

        logic.OnPurchase(evt: null!, state);

        string selectedReelSet = GetInGameProgress(state, "BuyFeatureReelSet");
        Assert.Contains(selectedReelSet, new[] { "ReelSet8", "ReelSet9" });
        Assert.Contains(GetInGameProgress(state, "BuySuperFreeSpins"), new[] { "0", "1" });
    }

    private static (bool success, string name) InvokeTryGetDisplayNameFromTestData(GameState state)
    {
        MethodInfo method = typeof(GameLogic).GetMethod(
            "TryGetDisplayNameFromTestData",
            BindingFlags.Static | BindingFlags.NonPublic)!;

        object[] args = { state, null! };
        bool success = (bool)method.Invoke(obj: null, args)!;
        return (success, (string)args[1]);
    }

    private static GameLogic CreateLogicWithRandom()
    {
        GameLogic logic = new GameLogic();
        Type current = logic.GetType();
        while (current != null)
        {
            FieldInfo? rngField = current.GetField("<Rng>k__BackingField", InstanceFlags)
                ?? current.GetField("_rng", InstanceFlags);
            if (rngField != null)
            {
                rngField.SetValue(logic, new FixedRandom());
                break;
            }

            current = current.BaseType!;
        }

        return logic;
    }

    private static GameState CreateStateWithTestData(ITestDataSection section)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        SetProperty(state, "TestData", section);
        return state;
    }

    private static GameState CreateStateWithPurchase(int purchaseId)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        SetProperty(state, "Tokens", CreateTokensObject(typeof(GameState).GetProperty("Tokens", InstanceFlags)!.PropertyType, 19, 20));
        SetProperty(
            state,
            "InGameProgress",
            CreateInGameProgressObject(
                typeof(GameState).GetProperty("InGameProgress", InstanceFlags)!.PropertyType,
                "BuyFeatureReelSet",
                "BuyFeatureDoubleMultiplier",
                "BuySuperFreeSpins"));

        Type purchaseType = typeof(GameState).GetProperty("Purchase", InstanceFlags)!.PropertyType;
        object purchase = FormatterServices.GetUninitializedObject(purchaseType);
        InitializeReferenceFields(purchaseType, purchase);
        FieldInfo? idField = purchaseType.GetField("<Id>k__BackingField", InstanceFlags) ?? purchaseType.GetField("_id", InstanceFlags);
        idField?.SetValue(purchase, purchaseId);
        SetProperty(state, "Purchase", purchase);
        return state;
    }

    private static object CreateMutableObject(Type type)
    {
        object instance = FormatterServices.GetUninitializedObject(type);

        foreach (FieldInfo field in type.GetFields(InstanceFlags))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType))
            {
                field.SetValue(instance, CreateDictionary(field.FieldType));
            }
        }

        return instance;
    }

    private static object CreateTokensObject(Type type, params int[] tokenIds)
    {
        object instance = CreateMutableObject(type);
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
                            dictionary[tokenId] = CreateDefaultValue(genericArgs[1]);
                        }
                    }
                }
            }
            else if (fieldValue is IList list && field.FieldType.IsGenericType)
            {
                Type itemType = field.FieldType.GetGenericArguments()[0];
                if (itemType == typeof(int))
                {
                    foreach (int tokenId in tokenIds)
                    {
                        list.Add(tokenId);
                    }
                }
            }
        }

        return instance;
    }

    private static object CreateInGameProgressObject(Type type, params string[] names)
    {
        object instance = CreateMutableObject(type);
        foreach (FieldInfo field in type.GetFields(InstanceFlags))
        {
            object? fieldValue = field.GetValue(instance);
            if (fieldValue is IDictionary dictionary)
            {
                Type[] genericArgs = field.FieldType.IsGenericType ? field.FieldType.GetGenericArguments() : Type.EmptyTypes;
                if (genericArgs.Length == 2 && genericArgs[0] == typeof(string))
                {
                    foreach (string name in names)
                    {
                        if (!dictionary.Contains(name))
                        {
                            dictionary[name] = CreateDefaultValue(genericArgs[1]);
                        }
                    }
                }
            }
            else if (fieldValue is IList list && field.FieldType.IsGenericType)
            {
                Type itemType = field.FieldType.GetGenericArguments()[0];
                if (itemType == typeof(string))
                {
                    foreach (string name in names)
                    {
                        list.Add(name);
                    }
                }
            }
        }

        return instance;
    }

    private static void InitializeReferenceFields(Type type, object instance)
    {
        foreach (FieldInfo field in type.GetFields(InstanceFlags))
        {
            if (field.GetValue(instance) != null || field.FieldType == typeof(string))
            {
                continue;
            }

            object? value = null;
            if (field.FieldType.IsValueType)
            {
                value = Activator.CreateInstance(field.FieldType);
            }
            else if (!field.FieldType.IsInterface && !field.FieldType.IsAbstract)
            {
                value = field.FieldType.GetConstructor(Type.EmptyTypes) != null
                    ? Activator.CreateInstance(field.FieldType)
                    : FormatterServices.GetUninitializedObject(field.FieldType);
            }

            if (value != null)
            {
                field.SetValue(instance, value);
            }
        }
    }

    private static object? CreateDefaultValue(Type type)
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

    private static object? CreateDictionary(Type dictionaryType)
    {
        if (!dictionaryType.IsAbstract && dictionaryType.GetConstructor(Type.EmptyTypes) != null)
        {
            return Activator.CreateInstance(dictionaryType);
        }

        if (dictionaryType.IsGenericType)
        {
            Type[] args = dictionaryType.GetGenericArguments();
            Type concrete = typeof(Dictionary<,>).MakeGenericType(args);
            return Activator.CreateInstance(concrete);
        }

        return new Hashtable();
    }

    private static string GetInGameProgress(GameState state, string key)
    {
        object igp = typeof(GameState).GetProperty("InGameProgress", InstanceFlags)!.GetValue(state)!;
        MethodInfo getMethod = igp.GetType().GetMethod("Get", InstanceFlags)!;
        return (string)getMethod.Invoke(igp, new object[] { key })!;
    }

    private static void SetProperty(object target, string propertyName, object value)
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

    private sealed class TestDataSection : ITestDataSection
    {
        private readonly Dictionary<(string section, string key), string> _nestedValues;

        public TestDataSection(Dictionary<(string section, string key), string> nestedValues)
        {
            _nestedValues = nestedValues;
        }

        public string Name => "Root";
        public bool IsValid => true;
        public IReadOnlyList<ITestDataSection> Sections => Array.Empty<ITestDataSection>();
        public bool HasAttributes => false;
        public bool HasSections => false;

        public bool TryGetSection(string key, out ITestDataSection value)
        {
            value = null!;
            return false;
        }

        public ITestDataSection GetSection(string key)
        {
            return null!;
        }

        public ITestDataSection GetSection(Func<ITestDataSection, bool> predicate)
        {
            return null!;
        }

        public bool TryGetSection(Func<ITestDataSection, bool> predicate, out ITestDataSection value)
        {
            value = null!;
            return false;
        }

        public bool IsDefined(string key) => false;
        public bool IsSectionDefined(string key) => false;

        public bool TryGetValue(string key, out string value)
        {
            value = string.Empty;
            return false;
        }

        public bool TryGetValue(string section, string key, out string value)
        {
            if (_nestedValues.TryGetValue((section, key), out string found))
            {
                value = found;
                return true;
            }

            value = string.Empty;
            return false;
        }

        public bool TryGetValue<T>(string key, out T value) where T : struct
        {
            value = default!;
            return false;
        }

        public bool TryGetValue<T>(string section, string key, out T value) where T : struct
        {
            value = default!;
            return false;
        }

        public bool TryGetQueue<T>(string key, out ITestDataQueue<T> value) where T : struct
        {
            value = null!;
            return false;
        }

        public bool TryGetQueue<T>(string section, string key, out ITestDataQueue<T> value) where T : struct
        {
            value = null!;
            return false;
        }

        public bool TryGetQueue(string key, out ITestDataQueue value)
        {
            value = null!;
            return false;
        }

        public bool TryGetQueue(string section, string key, out ITestDataQueue value)
        {
            value = null!;
            return false;
        }

        public bool TryGetList<T>(string key, out List<T> value) where T : struct
        {
            value = null!;
            return false;
        }

        public bool TryGetList<T>(string section, string key, out List<T> value) where T : struct
        {
            value = null!;
            return false;
        }

        public bool TryGetSectionQueue(string key, out ITestDataSectionQueue value)
        {
            value = null!;
            return false;
        }

        public ITestDataSectionQueue GetSectionQueue(string key)
        {
            return null!;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }
}
