using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Linq;

namespace Anvil.GameLogic.Config
{
    public class WildMultiplierConfig
    {
        private readonly SymbolConfig _triggerSymbol;
        private readonly WeightedSet<int> _multiplierSet;

        public bool Enabled { get; }
        public bool ApplyPerWinningLine { get; }
        public bool ApplyDuringTumble { get; }

        public WildMultiplierConfig(EngineConfiguration engineConfig, WildMultiplierConfigData data)
        {
            if (engineConfig == null)
                throw new ArgumentNullException(nameof(engineConfig));
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            Enabled = data.Enabled;
            _triggerSymbol = data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol)
                ? engineConfig.Symbols.Get(data.TriggerSymbol)
                : null;

            // Convert int[] weights to uint[] for WeightedSet constructor; use empty when not in config
            uint[] weights = data.MultiplierWeights?.Select(w => (uint)w).ToArray();
            _multiplierSet = new WeightedSet<int>(data.MultiplierValues ?? Array.Empty<int>(), weights ?? Array.Empty<uint>());
            
            ApplyPerWinningLine = data.ApplyPerWinningLine;
            ApplyDuringTumble = data.ApplyDuringTumble;
        }

        public static void Validate(EngineConfiguration engineConfig, WildMultiplierConfigData data, ConfigValidation validate)
        {
            if (data == null) return;

            if (data.MultiplierValues != null && data.MultiplierWeights != null)
            {
                if (data.MultiplierValues.Length != data.MultiplierWeights.Length)
                {
                    validate.AddError("MultiplierValues", "MultiplierValues and MultiplierWeights must have the same length");
                }

                for (int i = 0; i < data.MultiplierValues.Length; i++)
                {
                    if (data.MultiplierValues[i] <= 0)
                    {
                        validate.AddError($"MultiplierValues[{i}]", $"MultiplierValues[{i}] must be greater than 0");
                    }
                    if (data.MultiplierWeights[i] < 0)
                    {
                        validate.AddError($"MultiplierWeights[{i}]", $"MultiplierWeights[{i}] must be greater than or equal to 0");
                    }
                }
            }

            if (data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol))
            {
                validate.Symbol("TriggerSymbol", data.TriggerSymbol, engineConfig);
            }
        }

        public int GetRandomMultiplier(IRandom random)
        {
            if (!Enabled) return 1;
            return _multiplierSet.GetItem(random, "wild multiplier");
        }

        public bool IsWildSymbol(SymbolConfig symbol)
        {
            return Enabled && symbol != null && symbol.Equals(_triggerSymbol);
        }

        public SymbolConfig GetWildSymbol()
        {
            return Enabled ? _triggerSymbol : null;
        }
    }
}