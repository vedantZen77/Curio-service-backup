using System;
using System.Collections.Generic;

namespace Anvil.GameLogic.Config.Data
{
    public class Max_waysConfigData
    {
        public string Display;
        public DisplayDensityConfigData[] DisplayDensityConfig;
        public Dictionary<int, int[]> SegmentRanges;
        public int[] CascadeSafeZone;

        public Max_waysConfigData()
        {
        }
    }
}