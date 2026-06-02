using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic.Config
{
    public class MultiplierBombConfig
    {
        private readonly SymbolConfig _triggerSymbol;
        private readonly WeightedSet<int> _normalMultiplierSet;
        private readonly WeightedSet<int> _superMultiplierSet;
        private readonly Dictionary<int, SymbolConfig> _symbolMap;

        public bool Enabled { get; }

        public MultiplierBombConfig(EngineConfiguration engineConfig, MultiplierBombConfigData data)
        {
            if (engineConfig == null)
                throw new ArgumentNullException(nameof(engineConfig));
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            Enabled = data.Enabled;
            _triggerSymbol = data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol)
                ? engineConfig.Symbols.Get(data.TriggerSymbol)
                : null;

            int[] normalValues = data.MultiplierValues ?? Array.Empty<int>();
            uint[] normalWeights = data.MultiplierWeights?.Select(w => (uint)w).ToArray() ?? Array.Empty<uint>();
            _normalMultiplierSet = new WeightedSet<int>(normalValues, normalWeights);

            int[] superValues = data.SuperMultiplierValues ?? Array.Empty<int>();
            uint[] superWeights = data.SuperMultiplierWeights?.Select(w => (uint)w).ToArray() ?? Array.Empty<uint>();
            _superMultiplierSet = new WeightedSet<int>(superValues, superWeights);

            // Parse the multiplier-to-symbol map
            _symbolMap = new Dictionary<int, SymbolConfig>();
            if (data.Enabled && data.MultiplierBombSymbolMap != null)
            {
                foreach (var kvp in data.MultiplierBombSymbolMap)
                {
                    if (int.TryParse(kvp.Key, out int multiplierValue))
                    {
                        _symbolMap[multiplierValue] = engineConfig.Symbols.Get(kvp.Value);
                    }
                }
            }
        }

        public static void Validate(EngineConfiguration engineConfig, MultiplierBombConfigData data, ConfigValidation validate)
        {
            if (data == null) return;

            if (data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol))
            {
                validate.Symbol("TriggerSymbol", data.TriggerSymbol, engineConfig);
            }

            ValidateValuesAndWeights("MultiplierValues", "MultiplierWeights", data.MultiplierValues, data.MultiplierWeights, validate);
            ValidateValuesAndWeights("SuperMultiplierValues", "SuperMultiplierWeights", data.SuperMultiplierValues, data.SuperMultiplierWeights, validate);

            // Validate symbol map entries
            if (data.Enabled && data.MultiplierBombSymbolMap != null)
            {
                foreach (var kvp in data.MultiplierBombSymbolMap)
                {
                    validate.Symbol($"MultiplierBombSymbolMap[{kvp.Key}]", kvp.Value, engineConfig);
                }
            }
        }

        public SymbolConfig GetTriggerSymbol()
        {
            return Enabled ? _triggerSymbol : null;
        }

        public bool IsBombSymbol(SymbolConfig symbol)
        {
            return Enabled && symbol != null && symbol.Equals(_triggerSymbol);
        }

        public int GetRandomMultiplier(IRandom random, bool isSuperMode)
        {
            if (!Enabled)
                return 0;

            return isSuperMode
                ? _superMultiplierSet.GetItem(random, "multiplier bomb super")
                : _normalMultiplierSet.GetItem(random, "multiplier bomb normal");
        }

        /// <summary>
        /// Returns the per-multiplier SymbolConfig for a given multiplier value.
        /// Returns null if the multiplier is not mapped.
        /// </summary>
        public SymbolConfig GetSymbolForMultiplier(int multiplierValue)
        {
            if (!Enabled)
                return null;

            _symbolMap.TryGetValue(multiplierValue, out var symbol);
            return symbol;
        }

        /// <summary>
        /// Returns the multiplier value for a symbol that is already an identity symbol (e.g. MultiplierBomb4x).
        /// Returns 0 if the symbol is the trigger (base MultiplierBomb) meaning "assign random".
        /// Returns null if the symbol is not any bomb symbol.
        /// </summary>
        public int? GetMultiplierForSymbol(SymbolConfig symbol)
        {
            if (!Enabled || symbol == null)
                return null;

            if (_triggerSymbol != null && symbol.Equals(_triggerSymbol))
                return 0; // trigger = assign random

            foreach (var kvp in _symbolMap)
            {
                if (kvp.Value != null && kvp.Value.Equals(symbol))
                    return kvp.Key;
            }

            return null;
        }

        /// <summary>
        /// Returns all symbol configs that represent a multiplier bomb (trigger + identity symbols).
        /// Used to find every bomb on the display so bombs that land after cascade are included in win calculation.
        /// </summary>
        public IEnumerable<SymbolConfig> GetAllBombSymbols()
        {
            if (!Enabled)
                yield break;

            if (_triggerSymbol != null)
                yield return _triggerSymbol;

            if (_symbolMap != null)
            {
                foreach (var symbol in _symbolMap.Values)
                {
                    if (symbol != null)
                        yield return symbol;
                }
            }
        }

        private static void ValidateValuesAndWeights(
            string valuesName,
            string weightsName,
            int[] values,
            int[] weights,
            ConfigValidation validate)
        {
            if (values == null && weights == null)
            {
                return;
            }

            if (values == null || values.Length == 0)
            {
                validate.AddError(valuesName, $"{valuesName} must have at least one item");
                return;
            }

            if (weights == null || weights.Length == 0)
            {
                validate.AddError(weightsName, $"{weightsName} must have at least one item");
                return;
            }

            if (values.Length != weights.Length)
            {
                validate.AddError(valuesName, $"{valuesName} and {weightsName} must have the same length");
                return;
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] <= 0)
                {
                    validate.AddError($"{valuesName}[{i}]", $"{valuesName}[{i}] must be greater than 0");
                }

                if (weights[i] < 0)
                {
                    validate.AddError($"{weightsName}[{i}]", $"{weightsName}[{i}] must be greater than or equal to 0");
                }
            }
        }
    }
}
