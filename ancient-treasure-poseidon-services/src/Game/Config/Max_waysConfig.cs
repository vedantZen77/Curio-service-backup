using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class Max_waysConfig
    {
        public string Display
        {
            get;
        }

        public WeightedSet<DisplayDensityConfig> DisplayDensities
        {
            get;
        }

        public IReadOnlyDictionary<int, int[]> SegmentRanges
        {
            get;
        }

        public int[] CascadeSafeZone
        {
            get;
        }

        public Max_waysConfig(Max_waysConfigData data)
        {
            this.Display = data.Display;
            List<DisplayDensityConfig> displayDensityConfigs = new List<DisplayDensityConfig>();
            List<uint> nums = new List<uint>();
            DisplayDensityConfigData[] displayDensityConfig = data.DisplayDensityConfig;
            for (int i = 0; i < (int)displayDensityConfig.Length; i++)
            {
                DisplayDensityConfigData displayDensityConfigDatum = displayDensityConfig[i];
                displayDensityConfigs.Add(new DisplayDensityConfig(displayDensityConfigDatum));
                nums.Add(displayDensityConfigDatum.Weight);
            }
            this.DisplayDensities = new WeightedSet<DisplayDensityConfig>(displayDensityConfigs, nums);
            this.SegmentRanges = data.SegmentRanges;
            this.CascadeSafeZone = data.CascadeSafeZone;
        }

        internal static void Validate(EngineConfiguration config, Max_waysConfigData[] data, ConfigValidation validate)
        {
            for (int i = 0; i < (int)data.Length; i++)
            {
                string str = string.Format("{0}[{1}]", "Max_waysConfig", i);
                Max_waysConfigData maxWaysConfigDatum = data[i];
                validate.SetTitle(str);
                DisplayConfig displayConfig = validate.Display("Display", maxWaysConfigDatum.Display, config);
                if (displayConfig != null)
                {
                    int columns = displayConfig.Columns;
                    int rows = displayConfig.Rows;
                    for (int j = 0; j < (int)maxWaysConfigDatum.DisplayDensityConfig.Length; j++)
                    {
                        DisplayDensityConfigData displayDensityConfig = maxWaysConfigDatum.DisplayDensityConfig[j];
                        string str1 = string.Format("{0}[{1}]", "DisplayDensityConfig", j);
                        validate.SetTitle(string.Concat(str, ".", str1));
                        validate.WithinRange<int>("Density", displayDensityConfig.Density, 2, rows);
                        validate.ArrayLength<uint[]>("DensityWeights", displayDensityConfig.DensityWeights, columns);
                        for (int k = 0; k < (int)displayDensityConfig.DensityWeights.Length; k++)
                        {
                            string str2 = string.Format("{0}[{1}]", "DensityWeights", k);
                            validate.SetTitle(string.Concat(new string[] { str, ".", str1, ".", str2 }));
                            uint[] densityWeights = displayDensityConfig.DensityWeights[k];
                            validate.Weights<int>("DensityWeights", densityWeights, displayDensityConfig.Density);
                        }
                    }
                }
            }
        }
    }
}