using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Anvil.Core.Engine;
using Anvil.GameLogic;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine;
using Xunit;

namespace Game.Tests;

public class MaxWaysModuleGridSeedTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void ModifyDisplaySeed_SetsColumnHeights_ForValid6ColumnSeed()
    {
        Max_waysModule module = CreateModuleForDisplay("ReelSet1");
        GameState state = CreateState("ReelSet1");
        int[][] seed = CreateSeed(columns: 6, stackHeight: 2, height: 2);

        module.ModifyDisplaySeed(state, new FixedRandom(), config: null, seed);

        Assert.All(seed, reel => Assert.Equal(5, reel[1]));
    }

    [Fact]
    public void ModifyDisplaySeed_Throws_WhenSeedHasLessThan6Columns()
    {
        Max_waysModule module = CreateModuleForDisplay("ReelSet1");
        GameState state = CreateState("ReelSet1");
        int[][] seed = CreateSeed(columns: 5, stackHeight: 1, height: 2);

        Assert.ThrowsAny<Exception>(() => module.ModifyDisplaySeed(state, new FixedRandom(), config: null, seed));
    }

    [Fact]
    public void ModifyDisplaySeed_Throws_WhenAColumnIsNull()
    {
        Max_waysModule module = CreateModuleForDisplay("ReelSet1");
        GameState state = CreateState("ReelSet1");
        int[][] seed = CreateSeed(columns: 6, stackHeight: 1, height: 2);
        seed[4] = null!;

        Assert.ThrowsAny<Exception>(() => module.ModifyDisplaySeed(state, new FixedRandom(), config: null, seed));
    }

    [Fact]
    public void ModifyDisplaySeed_Throws_WhenAColumnHasNoHeightSlot()
    {
        Max_waysModule module = CreateModuleForDisplay("ReelSet1");
        GameState state = CreateState("ReelSet1");
        int[][] seed = CreateSeed(columns: 6, stackHeight: 1, height: 2);
        seed[2] = new[] { 10 };

        Assert.ThrowsAny<Exception>(() => module.ModifyDisplaySeed(state, new FixedRandom(), config: null, seed));
    }

    [Fact]
    public void ModifyDisplaySeed_AppliesSegmentRangeOnlyToTargetColumns_ForReelSet8()
    {
        Max_waysModule module = CreateModuleForDisplay("ReelSet8", includeSegments: true);
        GameState state = CreateState("ReelSet8");
        SetToken(state, tokenId: 19, value: 1L); // BuyFeatureActive

        int[][] seed = CreateSeed(columns: 6, stackHeight: 500, height: 5);
        int[] originalStarts = seed.Select(x => x[0]).ToArray();

        module.ModifyDisplaySeed(state, new FixedRandom(), config: null, seed);

        int[] targetedColumns = { 0, 1, 2, 5 };
        int[] nonTargetedColumns = { 3, 4 };

        foreach (int index in targetedColumns)
        {
            Assert.InRange(seed[index][0], 45, 69);
        }

        foreach (int index in nonTargetedColumns)
        {
            Assert.Equal(originalStarts[index], seed[index][0]);
        }
    }

    private static Max_waysModule CreateModuleForDisplay(string displayName, bool includeSegments = false)
    {
        DisplayDensityConfigData densityConfig = new DisplayDensityConfigData
        {
            Type = "Strong",
            Weight = 1,
            Density = new[] { 5 },
            DensityWeights = Enumerable.Range(0, 6).Select(_ => new uint[] { 1 }).ToArray()
        };

        Max_waysConfigData maxWays = new Max_waysConfigData
        {
            Display = displayName,
            DisplayDensityConfig = new[] { densityConfig },
            SegmentRanges = includeSegments
                ? new Dictionary<int, int[]>
                {
                    [2] = new[] { 0, 9 },
                    [3] = new[] { 10, 24 },
                    [4] = new[] { 25, 44 },
                    [5] = new[] { 45, 69 }
                }
                : null
        };

        return new Max_waysModule(new[] { maxWays });
    }

    private static GameState CreateState(string displayGeneratorName)
    {
        GameState state = (GameState)FormatterServices.GetUninitializedObject(typeof(GameState));
        SetProperty(state, "DisplayGenerator", new FakeDisplayGenerator(displayGeneratorName));
        SetProperty(state, "InGameProgress", CreateInGameProgressObject(typeof(GameState).GetProperty("InGameProgress", InstanceFlags)!.PropertyType, "DensityIndices"));
        SetProperty(state, "Tokens", CreateTokensObject(typeof(GameState).GetProperty("Tokens", InstanceFlags)!.PropertyType, 1, 19, 20));
        SetProperty(state, "TestData", new EmptyTestDataSection());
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

    private static void SetToken(GameState state, int tokenId, long value)
    {
        object tokens = typeof(GameState).GetProperty("Tokens", InstanceFlags)!.GetValue(state)!;
        MethodInfo setMethod = tokens.GetType().GetMethod(
            "Set",
            InstanceFlags,
            binder: null,
            types: new[] { typeof(int), typeof(long) },
            modifiers: null)!;
        setMethod.Invoke(tokens, new object[] { tokenId, value });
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

    private static int[][] CreateSeed(int columns, int stackHeight, int height)
    {
        int[][] seed = new int[columns][];
        for (int i = 0; i < columns; i++)
        {
            seed[i] = new[] { stackHeight + i, height };
        }

        return seed;
    }

    private sealed class EmptyTestDataSection : ITestDataSection
    {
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

    private sealed class FakeDisplayGenerator : IDisplayGenerator
    {
        public FakeDisplayGenerator(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public int[][] GenerateDisplaySeed(IRandom rng, ITestDataSection testData)
        {
            throw new NotImplementedException();
        }

        public Display GenerateDisplay(DisplaySeed seed)
        {
            throw new NotImplementedException();
        }

        public void AuditSpin(DisplaySeed seed, Audit audit)
        {
        }

        public bool TryProcessCollapse(
            IRandom rng,
            ITestDataSection testData,
            DisplaySeed previousSeed,
            IReadOnlyList<int> collapseIndexes,
            Display previousDisplay,
            out int[][] seed)
        {
            seed = null!;
            return false;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public byte[] GetBytes(int length) => new byte[length];
        public void FillBytes(byte[] bytes) => Array.Clear(bytes, 0, bytes.Length);
    }
}
