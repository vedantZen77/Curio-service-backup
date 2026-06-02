using System;

namespace Anvil.GameLogic.Config.Data
{
    public class FreeSpinMultiplierConfigData
    {
        public bool Enabled;

        public string TriggerSymbol;

        public int[] MultiplierWeights;

        public FreeSpinMultiplierConfigData()
        {
            // Defaults only when config file omits the block; all values should come from config.
            Enabled = false;
            TriggerSymbol = null;
            MultiplierWeights = null;
        }
    }
}

