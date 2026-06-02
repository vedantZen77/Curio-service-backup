using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine.Configuration;
using System;

namespace Anvil.GameLogic.Config
{
    public class FreeSpinMultiplierConfig
    {
        private readonly SymbolConfig _triggerSymbol;

        public bool Enabled { get; }
        public int[] MultiplierWeights { get; }

        public FreeSpinMultiplierConfig(EngineConfiguration engineConfig, FreeSpinMultiplierConfigData data)
        {
            if (engineConfig == null)
                throw new ArgumentNullException(nameof(engineConfig));
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            Enabled = data.Enabled;
            _triggerSymbol = data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol)
                ? engineConfig.Symbols.Get(data.TriggerSymbol)
                : null;
            MultiplierWeights = data.MultiplierWeights;
        }

        public static void Validate(EngineConfiguration engineConfig, FreeSpinMultiplierConfigData data, ConfigValidation validate)
        {
            if (data == null) return;

            if (data.Enabled && !string.IsNullOrWhiteSpace(data.TriggerSymbol))
            {
                validate.Symbol("TriggerSymbol", data.TriggerSymbol, engineConfig);
            }

            if (data.MultiplierWeights != null)
            {
                for (int i = 0; i < data.MultiplierWeights.Length; i++)
                {
                    if (data.MultiplierWeights[i] < 0)
                    {
                        validate.AddError($"MultiplierWeights[{i}]", $"MultiplierWeights[{i}] must be greater than or equal to 0");
                    }
                }
            }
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

