using System;

namespace Anvil.GameLogic.Config.Data
{
    public class WildMultiplierConfigData
    {
        public bool Enabled;

        public string TriggerSymbol;

        public int[] MultiplierValues;

        public int[] MultiplierWeights;

        public bool ApplyPerWinningLine;

        public bool ApplyDuringTumble;

        public WildMultiplierConfigData()
        {
            Enabled = true;
            TriggerSymbol = "Wild";
            MultiplierValues = new int[] { 1, 2, 3, 5, 8, 10, 15, 20, 30, 40, 100 };
            MultiplierWeights = new int[] { 100, 80, 70, 60, 50, 40, 30, 20, 15, 10, 5 };
            ApplyPerWinningLine = true;
            ApplyDuringTumble = true;
        }
    }
}