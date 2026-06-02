using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic
{
    public class StageConfigModule
    {
        private List<StageConfig> _stageConfigs;

        public StageConfigModule(EngineConfiguration config, StageConfigData[] data)
        {
            this._stageConfigs = new List<StageConfig>();
            StageConfigData[] stageConfigDataArray = data;
            for (int i = 0; i < (int)stageConfigDataArray.Length; i++)
            {
                StageConfigData stageConfigDatum = stageConfigDataArray[i];
                this._stageConfigs.Add(new StageConfig(config, stageConfigDatum));
            }
        }

        internal StageConfig GetStageConfig(GameState st)
        {
            StageConfig stageConfig = this._stageConfigs.FirstOrDefault<StageConfig>((StageConfig x) => x.StageName == st.Stage.Name);
            if (stageConfig == null)
            {
                // Fallback mapping: redirect undefined specialized free-spin stages to standard FreeSpins config

                throw new Exception(string.Concat("Could not find configuration for stage [", st.Stage.Name, "]"));
            }
            return stageConfig;
        }

        internal StageConfig GetStageConfig(string stageName)
        {
            StageConfig stageConfig = this._stageConfigs.FirstOrDefault<StageConfig>((StageConfig x) => x.StageName == stageName);
            if (stageConfig == null)
            {
                throw new Exception(string.Concat("Could not find configuration for stage [", stageName, "]"));
            }
            return stageConfig;
        }

        internal FreeSpinsConfig GetFreeSpinsConfig(int targetStageIndex)
        {
            for (int i = 0; i < this._stageConfigs.Count; i++)
            {
                StageConfig stageConfig = this._stageConfigs[i];
                if (stageConfig.FreeSpinsConfigs == null || stageConfig.FreeSpinsConfigs.Count == 0)
                {
                    continue;
                }
                FreeSpinsConfig freeSpinsConfig = stageConfig.FreeSpinsConfigs.FirstOrDefault<FreeSpinsConfig>((FreeSpinsConfig x) => x.StageIndex == targetStageIndex);
                if (freeSpinsConfig != null)
                {
                    return freeSpinsConfig;
                }
            }
            throw new Exception(string.Concat("Could not find free spins configuration targeting stage index [", targetStageIndex.ToString(), "]"));
        }
    }
}