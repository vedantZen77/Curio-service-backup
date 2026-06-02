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
            // Defaults only when config file omits the block; all values should come from config.
            Enabled = false;
            TriggerSymbol = null;
            MultiplierValues = null;
            MultiplierWeights = null;
            ApplyPerWinningLine = true;
            ApplyDuringTumble = true;
        }
    }
}