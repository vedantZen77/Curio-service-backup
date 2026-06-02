using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class FreeSpinsConfig
    {
        public int AchievementId
        {
            get;
        }

        public int ExtraTriggerSpinsPerSymbol
        {
            get;
        }

        public int StageIndex
        {
            get;
        }

        public int SymbolsRequiredForTrigger
        {
            get;
        }

        public int TriggerSpins
        {
            get;
        }

        public SymbolConfig TriggerSymbol
        {
            get;
        }

        public SymbolConfig SecondaryTriggerSymbol
        {
            get;
        }

        public int MinimumSecondarySymbolCountForTrigger
        {
            get;
        }

        public int InitialMultiplier1xWeight
        {
            get;
        }

        public int InitialMultiplier2xWeight
        {
            get;
        }

        public IReadOnlyList<int> ExtraFreeSpinsWeights
        {
            get;
        }

        public bool EnableChoice
        {
            get;
        }

        public IReadOnlyList<int> InitialMultiplierValues
        {
            get;
        }

        public IReadOnlyList<int> InitialMultiplierWeights
        {
            get;
        }



        public int InitialMultiplier
        {
            get;
        }

        public FreeSpinsConfig(EngineConfiguration config, FreeSpinsConfigData data)
        {
            this.TriggerSymbol = config.Symbols.Get(data.TriggerSymbol);
            this.SymbolsRequiredForTrigger = data.RequiredSymbolCountForTrigger;
            this.TriggerSpins = data.FreeSpinsOnTrigger;
            this.ExtraTriggerSpinsPerSymbol = data.ExtraFreeSpinsPerSymbolOnTrigger;
            try
            {
                this.StageIndex = config.GameStages.Get(data.Stage).Index;
            }
            catch
            {
                // Fallback to standard FreeSpins stage if the specified stage isn't defined
                this.StageIndex = config.GameStages.Get("FreeSpins").Index;
            }

            if (!string.IsNullOrWhiteSpace(data.SecondaryTriggerSymbol))
            {
                this.SecondaryTriggerSymbol = config.Symbols.Get(data.SecondaryTriggerSymbol);
                this.MinimumSecondarySymbolCountForTrigger = Math.Max(0, data.MinimumSecondarySymbolCountForTrigger);
            }

            // Optional density-based fields
            if (data.InitialMultiplierValues != null)
            {
                this.InitialMultiplierValues = new List<int>(data.InitialMultiplierValues);
            }
            if (data.InitialMultiplierWeights != null)
            {
                this.InitialMultiplierWeights = new List<int>(data.InitialMultiplierWeights);
            }
            if (data.ExtraFreeSpinsWeights != null)
            {
                this.ExtraFreeSpinsWeights = new List<int>(data.ExtraFreeSpinsWeights);
            }

            this.InitialMultiplier = Math.Max(0, data.InitialMultiplier);
            this.EnableChoice = data.EnableChoice;
        }

        private static int FindAchievementId(string name, EngineConfiguration config)
        {
            using (IEnumerator<IAchievement> enumerator = config.Achievements.GetEnumerator())
            {
                while (enumerator.MoveNext())
                {
                    IAchievement current = enumerator.Current;
                    if (!current.Name.Equals(name))
                    {
                        continue;
                    }
                    return current.Id;
                }
            }
            throw new AnvilRuntimeException(string.Concat("Invalid achievement name: ", name), null);
        }

        internal static void Validate(EngineConfiguration config, string parentName, FreeSpinsConfigData data, ConfigValidation validate)
        {
            if (data == null)
            {
                // No free spins configured in this context; nothing to validate
                return;
            }
            validate.SetTitle(string.Concat(parentName, ".FreeSpins"));
            validate.AboveZero<int>("RequiredSymbolCountForTrigger", data.RequiredSymbolCountForTrigger);
            validate.GreaterThanOrEqualTo<int>("ExtraFreeSpinsPerSymbolOnTrigger", data.ExtraFreeSpinsPerSymbolOnTrigger, 0);
            validate.Stage("Stage", data.Stage, EngineState.FreeSpin, config);
            validate.Symbol("TriggerSymbol", data.TriggerSymbol, config);

            if (!string.IsNullOrWhiteSpace(data.SecondaryTriggerSymbol))
            {
                validate.Symbol("SecondaryTriggerSymbol", data.SecondaryTriggerSymbol, config);
                validate.GreaterThanOrEqualTo<int>("MinimumSecondarySymbolCountForTrigger", data.MinimumSecondarySymbolCountForTrigger, 1);
            }

            // Optional density-based fields
            if ((data.InitialMultiplierValues != null) != (data.InitialMultiplierWeights != null))
            {
                throw new AnvilRuntimeException("InitialMultiplierValues and InitialMultiplierWeights must both be provided together.", null);
            }
            if (data.InitialMultiplierValues != null)
            {
                if (data.InitialMultiplierValues.Length != data.InitialMultiplierWeights.Length)
                {
                    throw new AnvilRuntimeException("InitialMultiplierValues and InitialMultiplierWeights lengths must match.", null);
                }
                for (int i = 0; i < data.InitialMultiplierValues.Length; i++)
                {
                    if (data.InitialMultiplierValues[i] <= 0)
                    {
                        throw new AnvilRuntimeException("InitialMultiplierValues must be positive integers.", null);
                    }
                    if (data.InitialMultiplierWeights[i] < 0)
                    {
                        throw new AnvilRuntimeException("InitialMultiplierWeights must be non-negative.", null);
                    }
                }
            }
            if (data.ExtraFreeSpinsWeights != null)
            {
                if (data.ExtraFreeSpinsWeights.Length != 10)
                {
                    throw new AnvilRuntimeException("ExtraFreeSpinsWeights must have length 10 for +1..+10.", null);
                }
                for (int i = 0; i < data.ExtraFreeSpinsWeights.Length; i++)
                {
                    if (data.ExtraFreeSpinsWeights[i] < 0)
                    {
                        throw new AnvilRuntimeException("ExtraFreeSpinsWeights must be non-negative.", null);
                    }
                }
            }
            if (data.InitialMultiplier < 0)
            {
                throw new AnvilRuntimeException("InitialMultiplier must be non-negative.", null);
            }
            

        }
    }
}