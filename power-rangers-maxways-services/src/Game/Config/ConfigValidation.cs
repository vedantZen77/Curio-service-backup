using Anvil.Core.Engine.Configuration;
using Anvil.Slot.Engine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Anvil.Slot.Engine.Configuration
{
    public class ConfigValidation : IDisposable
    {
        public string title;

        private List<string> errors;

        public ConfigValidation(string Title)
        {
            this.title = Title;
            this.errors = new List<string>();
        }

        public T AboveZero<T>(string name, T value)
        where T : IComparable<T>
        {
            return this.GreaterThan<T>(name, value, (T)Convert.ChangeType(0, typeof(T)));
        }

        internal T[] AboveZero<T>(string name, T[] values)
        where T : IComparable<T>
        {
            return this.GreaterThan<T>(name, values, (T)Convert.ChangeType(0, typeof(T)));
        }

        internal IAchievement AchievementByName(string name, string achievementName, EngineConfiguration config)
        {
            using (IEnumerator<IAchievement> enumerator = config.Achievements.GetEnumerator())
            {
                while (enumerator.MoveNext())
                {
                    IAchievement current = enumerator.Current;
                    if (!current.Name.Equals(achievementName))
                    {
                        continue;
                    }
                    return current;
                }
            }
            this.AddError(name, string.Concat("Invalid achievement name configured \"", achievementName, "\""));
            return null;
        }

        internal void AddError(string name, string description)
        {
            this.errors.Add(string.Concat(new string[] { "Configuration error: Script.", this.title, ".", name, ": ", description }));
        }

        internal void ArrayLength<T>(string name, T[] arr, int length)
        {
            if (!this.ObjectNonNull(name, arr))
            {
                return;
            }
            if ((int)arr.Length != length)
            {
                this.AddError(name, string.Format("Invalid array length configured. Expected: \"{0}\" Actual: \"{1}\"", length, (int)arr.Length));
            }
        }

        internal void BonusGame(string name, string bonusName, EngineConfiguration config)
        {
            if (!config.BonusGames.HasType(bonusName))
            {
                this.AddError(name, string.Concat("Invalid BonusGame name provided \"", bonusName, "\""));
            }
        }

        public decimal DecimalWithinRange(string name, decimal value, decimal min, decimal max)
        {
            if (!(value >= min) || !(value <= max))
            {
                this.AddError(name, string.Format("Invalid decimal value \"{0}\". Valid range: [{1}, {2}]", value, min, max));
            }
            return value;
        }

        internal DisplayConfig Display(string name, string value, EngineConfiguration config)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                this.AddError(name, "Empty Display name provided");
                return null;
            }
            DisplayConfig displayConfig = config.Displays.FirstOrDefault<DisplayConfig>((DisplayConfig x) => x.Name.Equals(value));
            if (displayConfig == null)
            {
                this.AddError(name, string.Concat("Invalid Display name provided: \"", value, "\""));
            }
            return displayConfig;
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (this.errors.Count > 0)
                {
                    StringBuilder stringBuilder = new StringBuilder();
                    foreach (string error in this.errors)
                    {
                        stringBuilder.AppendLine(error);
                    }
                    throw new Exception(stringBuilder.ToString());
                }
                this.errors = null;
            }
        }

        internal void Distinct<T>(string name, T[] arr)
        {
            if (!this.ObjectNonNull(name, arr))
            {
                return;
            }
            if (arr.Distinct<T>().Count<T>() != (int)arr.Length)
            {
                this.AddError(name, "Items in the array are not distinct.");
            }
        }

        ~ConfigValidation()
        {
            this.Dispose(false);
        }

        public T GreaterThan<T>(string name, T value, T compare)
        where T : IComparable<T>
        {
            if (value.CompareTo(compare) > 0)
            {
                return value;
            }
            this.AddError(name, string.Format("Value provided ({0}) is not greater than expected value ({1})", value, compare));
            return value;
        }

        internal T[] GreaterThan<T>(string name, T[] values, T compare)
        where T : IComparable<T>
        {
            for (int i = 0; i < (int)values.Length; i++)
            {
                this.GreaterThan<T>(string.Format("{0}[{1}]", name, i), values[i], compare);
            }
            return values;
        }

        public T GreaterThanOrEqualTo<T>(string name, T value, T compare)
        where T : IComparable<T>
        {
            if (value.CompareTo(compare) >= 0)
            {
                return value;
            }
            this.AddError(name, string.Format("Value provided ({0}) is not greater than or equal to expected value ({1})", value, compare));
            return value;
        }

        internal T[] GreaterThanOrEqualTo<T>(string name, T[] values, T compare)
        where T : IComparable<T>
        {
            for (int i = 0; i < (int)values.Length; i++)
            {
                this.GreaterThanOrEqualTo<T>(string.Format("{0}[{1}]", name, i), values[i], compare);
            }
            return values;
        }

        public InGameProgressItemConfig IGPName(string name, string value, EngineConfiguration config)
        {
            InGameProgressItemConfig inGameProgressItemConfig;
            if (config.InGameProgress.TryGet(value, out inGameProgressItemConfig))
            {
                return inGameProgressItemConfig;
            }
            this.AddError(name, "Invalid InGameProgress item name provided: {value}");
            return null;
        }

        public T LessThan<T>(string name, T value, T compare)
        where T : IComparable<T>
        {
            if (value.CompareTo(compare) < 0)
            {
                return value;
            }
            this.AddError(name, string.Format("Value provided ({0}) is not less than expected value ({1})", value, compare));
            return value;
        }

        public T[] LessThan<T>(string name, T[] value, T compare)
        where T : IComparable<T>
        {
            for (int i = 0; i < (int)value.Length; i++)
            {
                this.LessThan<T>(string.Format("{0}[{1}]", name, i), value[i], compare);
            }
            return value;
        }

        public T LessThanOrEqualTo<T>(string name, T value, T compare)
        where T : IComparable<T>
        {
            if (value.CompareTo(compare) <= 0)
            {
                return value;
            }
            this.AddError(name, string.Format("Value provided ({0}) is not less than or equal to expected value ({1})", value, compare));
            return value;
        }

        public T[] LessThanOrEqualTo<T>(string name, T[] value, T compare)
        where T : IComparable<T>
        {
            for (int i = 0; i < (int)value.Length; i++)
            {
                this.LessThanOrEqualTo<T>(string.Format("{0}[{1}]", name, i), value[i], compare);
            }
            return value;
        }

        internal bool NotEmptyString(string name, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return true;
            }
            this.AddError(name, "String value is null or empty.");
            return false;
        }

        internal bool ObjectNonNull(string name, object obj)
        {
            if (obj != null)
            {
                return true;
            }
            this.AddError(name, "Object is not configured");
            return false;
        }

        internal PayTableConfig PayTable(string name, string value, EngineConfiguration config)
        {
            if (config.PayTables.IsDefined(value))
            {
                return config.PayTables.Get(value);
            }
            this.AddError(name, string.Concat("Invalid PayTable name provided \"", value, "\""));
            return null;
        }

        internal ConfigValidation SetTitle(string name)
        {
            this.title = name;
            return this;
        }

        internal GameStageConfig Stage(string name, string stageName, EngineConfiguration config)
        {
            if (config.GameStages.IsDefined(stageName))
            {
                return config.GameStages.Get(stageName);
            }
            this.AddError(name, string.Concat("Invalid Stage name provided \"", stageName, "\""));
            return null;
        }

        internal void Stage(string name, string stageName, EngineState state, EngineConfiguration config)
        {
            GameStageConfig gameStageConfig = this.Stage(name, stageName, config);
            if (gameStageConfig != null && gameStageConfig.EngineState != state)
            {
                this.AddError(name, string.Format("Invalid Stage State configured. Expected: \"{0}\" Actual: \"{1}\"", state, gameStageConfig.EngineState));
            }
        }

        internal void Stages(string name, string[] stageNames, EngineConfiguration config)
        {
            for (int i = 0; i < (int)stageNames.Length; i++)
            {
                this.Stage(string.Format("{0}[{1}]", name, i), stageNames[i], config);
            }
        }

        internal void StringInList(string name, string value, IReadOnlyList<string> list)
        {
            this.NotEmptyString(name, value);
            if (!list.Contains<string>(value))
            {
                this.AddError(name, string.Concat("Value \"", value, "\" is not in provided string list."));
            }
        }

        public SymbolConfig Symbol(string name, string symbolName, EngineConfiguration config)
        {
            SymbolConfig symbolConfig;
            if (!this.NotEmptyString(name, symbolName))
            {
                return null;
            }
            try
            {
                return config.Symbols.Get(symbolName);
            }
            catch
            {
                this.AddError(name, string.Concat("Invalid Symbol name provided \"", symbolName, "\""));
                symbolConfig = null;
            }
            return symbolConfig;
        }

        internal List<SymbolConfig> Symbols(string name, string[] values, EngineConfiguration config)
        {
            if (!this.ObjectNonNull(name, values))
            {
                return null;
            }
            return this.Symbols(name, values.ToList<string>(), config);
        }

        internal List<SymbolConfig> Symbols(string name, List<string> values, EngineConfiguration config)
        {
            List<SymbolConfig> symbolConfigs = new List<SymbolConfig>();
            foreach (string value in values)
            {
                SymbolConfig symbolConfig = this.Symbol(name, value, config);
                if (symbolConfig == null)
                {
                    continue;
                }
                symbolConfigs.Add(symbolConfig);
            }
            return symbolConfigs;
        }

        internal TokenConfig Token(string name, string tokenName, EngineConfiguration config)
        {
            using (IEnumerator<TokenConfig> enumerator = config.Tokens.GetEnumerator())
            {
                while (enumerator.MoveNext())
                {
                    TokenConfig current = enumerator.Current;
                    if (!current.Name.Equals(tokenName))
                    {
                        continue;
                    }
                    return current;
                }
            }
            this.AddError(name, string.Concat("Invalid Token name configured \"", tokenName, "\""));
            return null;
        }

        internal uint[] Weights<T>(string name, uint[] weightings, T[] items)
        {
            if (!this.ObjectNonNull(name, weightings))
            {
                return weightings;
            }
            if (!this.ObjectNonNull(string.Concat(name, "->Items"), items))
            {
                return weightings;
            }
            if ((int)weightings.Length != (int)items.Length)
            {
                this.AddError(name, string.Format("Invalid number of weights for items provided; Expected: \"{0}\" Actual: \"{1}\"", (int)items.Length, (int)weightings.Length));
            }
            return weightings;
        }

        public T WithinRange<T>(string name, T value, T min, T max)
        where T : IComparable<T>
        {
            if (value.CompareTo(min) < 0 || value.CompareTo(max) > 0)
            {
                this.AddError(name, string.Format("Invalid {0} value ({1}) in expected range: [{2}, {3}]", new object[] { typeof(T), value, min, max }));
            }
            return value;
        }

        public T[] WithinRange<T>(string name, T[] value, T min, T max)
        where T : IComparable<T>
        {
            for (int i = 0; i < (int)value.Length; i++)
            {
                this.WithinRange<T>(string.Format("{0}[{1}]", name, i), value[i], min, max);
            }
            return value;
        }
    }
}
