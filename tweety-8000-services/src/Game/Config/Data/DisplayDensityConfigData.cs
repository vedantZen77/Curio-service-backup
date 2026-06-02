using System;

namespace Anvil.GameLogic.Config.Data
{
    public class DisplayDensityConfigData
    {
        public string Type;
        public uint Weight;
        public int[] Density;
        public uint[][] DensityWeights;

        public DisplayDensityConfigData()
        {
        }
    }
}