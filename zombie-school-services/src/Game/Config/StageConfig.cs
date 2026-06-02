using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class StageConfig
    {
        public Anvil.GameLogic.Config.FreeSpinsConfig FreeSpinsConfig
        {
            get;
        }

        public List<Anvil.GameLogic.Config.FreeSpinsConfig> FreeSpinsConfigs
        {
            get;
        }

        public int MultiplierIncreaseValuePerCollapse
        {
            get;
        }

        public List<SymbolConfig> ScatterSymbolProgression
        {
            get;
        }

        public SymbolConfig ScatterSymbolToReplace
        {
            get;
        }


        public string StageName
        {
            get;
        }

        public Dictionary<int, int> ScatterPayouts
        {
            get;
        }

        public IReadOnlyDictionary<string, Dictionary<int, int>> SymbolScatterPayouts
        {
            get;
        }



        public MaxWinConfig MaxWinConfig
        {
            get;
        }

        public StageConfig(EngineConfiguration config, StageConfigData data)
        {
            this.StageName = data.Stage;
            this.MultiplierIncreaseValuePerCollapse = data.MultiplierIncreaseValuePerCollapse;
            if (data.FreeSpinsList != null && data.FreeSpinsList.Length > 0)
            {
                this.FreeSpinsConfigs = new List<Anvil.GameLogic.Config.FreeSpinsConfig>();
                for (int i = 0; i < data.FreeSpinsList.Length; i++)
                {
                    this.FreeSpinsConfigs.Add(new Anvil.GameLogic.Config.FreeSpinsConfig(config, data.FreeSpinsList[i]));
                }
                // Backward compatibility: expose first as single
                this.FreeSpinsConfig = this.FreeSpinsConfigs[0];
            }
            else
            {
                if (data.FreeSpins != null)
                {
                    this.FreeSpinsConfig = new Anvil.GameLogic.Config.FreeSpinsConfig(config, data.FreeSpins);
                    this.FreeSpinsConfigs = new List<Anvil.GameLogic.Config.FreeSpinsConfig> { this.FreeSpinsConfig };
                }
                else
                {
                    // No free spins configured for this stage
                    this.FreeSpinsConfig = null;
                    this.FreeSpinsConfigs = new List<Anvil.GameLogic.Config.FreeSpinsConfig>();
                }
            }
            if (!string.IsNullOrWhiteSpace(data.ScatterSymbolToReplace))
            {
                this.ScatterSymbolToReplace = config.Symbols.Get(data.ScatterSymbolToReplace);
                this.ScatterSymbolProgression = config.Symbols.Get(data.ScatterSymbolProgression).ToList<SymbolConfig>();
            }
            // Build scatter payout lookup dictionary
            this.ScatterPayouts = new Dictionary<int, int>();
            Dictionary<string, Dictionary<int, int>> symbolSpecificPayouts = new Dictionary<string, Dictionary<int, int>>(StringComparer.OrdinalIgnoreCase);
            if (data.ScatterPayouts != null)
            {
                for (int i = 0; i < data.ScatterPayouts.Length; i++)
                {
                    ScatterPayoutData payout = data.ScatterPayouts[i];
                    if (payout.Count > 0 && payout.Multiplier >= 0)
                    {
                        if (!string.IsNullOrWhiteSpace(payout.TriggerSymbol))
                        {
                            SymbolConfig triggerSymbol = config.Symbols.Get(payout.TriggerSymbol);
                            string normalizedName = triggerSymbol?.Name ?? payout.TriggerSymbol;
                            if (!symbolSpecificPayouts.TryGetValue(normalizedName, out Dictionary<int, int> symbolPayout))
                            {
                                symbolPayout = new Dictionary<int, int>();
                                symbolSpecificPayouts[normalizedName] = symbolPayout;
                            }
                            symbolPayout[payout.Count] = payout.Multiplier;
                        }
                        else
                        {
                            this.ScatterPayouts[payout.Count] = payout.Multiplier;
                        }
                    }
                }
            }
            this.SymbolScatterPayouts = symbolSpecificPayouts;


            if (data.MaxWin != null)
            {
                this.MaxWinConfig = new MaxWinConfig(config, data.Stage, data.MaxWin);
            }
            else
            {
                this.MaxWinConfig = null;
            }

        }

        internal static void Validate(EngineConfiguration config, StageConfigData[] data, ConfigValidation validate)
        {
            for (int i = 0; i < (int)data.Length; i++)
            {
                string str = string.Format("{0}[{1}]", "StageConfig", i);
                validate.SetTitle(str);
                StageConfigData stageConfigDatum = data[i];
                validate.Stage("Stage", stageConfigDatum.Stage, config);
                validate.GreaterThanOrEqualTo<int>("MultiplierIncreaseValuePerCollapse", stageConfigDatum.MultiplierIncreaseValuePerCollapse, 0);
                if (stageConfigDatum.ScatterSymbolToReplace != null)
                {
                    validate.Symbol("ScatterSymbolToReplace", stageConfigDatum.ScatterSymbolToReplace, config);
                    validate.Symbols("ScatterSymbolProgression", stageConfigDatum.ScatterSymbolProgression, config);
                }
                if (stageConfigDatum.FreeSpinsList != null && stageConfigDatum.FreeSpinsList.Length > 0)
                {
                    for (int j = 0; j < stageConfigDatum.FreeSpinsList.Length; j++)
                    {
                        Anvil.GameLogic.Config.FreeSpinsConfig.Validate(config, string.Concat(str, ".FreeSpinsList[", j.ToString(), "]"), stageConfigDatum.FreeSpinsList[j], validate);
                    }
                }
                else
                {
                    Anvil.GameLogic.Config.FreeSpinsConfig.Validate(config, str, stageConfigDatum.FreeSpins, validate);
                }

                if (stageConfigDatum.MaxWin != null)
                {
                    MaxWinConfig.Validate(str, stageConfigDatum.MaxWin, validate);
                }

                if (stageConfigDatum.ScatterPayouts != null)
                {
                    for (int j = 0; j < stageConfigDatum.ScatterPayouts.Length; j++)
                    {
                        ScatterPayoutData payout = stageConfigDatum.ScatterPayouts[j];
                        if (!string.IsNullOrWhiteSpace(payout.TriggerSymbol))
                        {
                            validate.Symbol("ScatterPayouts.TriggerSymbol", payout.TriggerSymbol, config);
                        }
                    }
                }

            }
        }

        public int GetScatterPayoutMultiplier(string symbolName, int count)
        {
            if (!string.IsNullOrWhiteSpace(symbolName))
            {
                if (TryGetSymbolSpecificMultiplier(symbolName, count, out int symbolMultiplier))
                {
                    return symbolMultiplier;
                }

                string fallbackSymbol = NormalizeSymbolNameForScatterFallback(symbolName);
                if (!string.Equals(fallbackSymbol, symbolName, StringComparison.OrdinalIgnoreCase) && TryGetSymbolSpecificMultiplier(fallbackSymbol, count, out int normalizedMultiplier))
                {
                    return normalizedMultiplier;
                }
            }

            if (this.ScatterPayouts != null && this.ScatterPayouts.TryGetValue(count, out int multiplier))
            {
                return multiplier;
            }

            return 0;
        }

        private bool TryGetSymbolSpecificMultiplier(string symbolName, int count, out int multiplier)
        {
            multiplier = 0;
            if (this.SymbolScatterPayouts != null && this.SymbolScatterPayouts.TryGetValue(symbolName, out Dictionary<int, int> symbolMap) && symbolMap.TryGetValue(count, out int symbolMultiplier))
            {
                multiplier = symbolMultiplier;
                return true;
            }
            return false;
        }

        private static string NormalizeSymbolNameForScatterFallback(string symbolName)
        {
            if (string.IsNullOrWhiteSpace(symbolName))
            {
                return symbolName;
            }

            if (symbolName.StartsWith("Super", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = symbolName.Substring(5);
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    return trimmed;
                }
            }

            return symbolName;
        }
    }
}