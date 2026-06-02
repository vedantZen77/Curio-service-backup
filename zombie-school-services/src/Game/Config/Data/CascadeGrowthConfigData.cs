using System;

namespace Anvil.GameLogic.Config.Data
{
    public class CascadeGrowthConfigData
    {
        public bool EnableCascadeGrowth;

        public int MinHeight;

        public int MaxHeight;

        public int[][] GrowthMatrix;

        public CascadeGrowthConfigData()
        {
            EnableCascadeGrowth = false;
            MinHeight = 2;
            MaxHeight = 7;
            GrowthMatrix = new int[0][];
        }
    }
}

