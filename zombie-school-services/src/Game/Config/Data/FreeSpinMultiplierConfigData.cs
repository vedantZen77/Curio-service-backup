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
            Enabled = true;
            TriggerSymbol = "Wild";
            MultiplierWeights = null; // Optional: if null, use uniform weights
        }
    }
}

