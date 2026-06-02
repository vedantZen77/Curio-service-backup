using System;
using System.Collections.Generic;

namespace Anvil.GameLogic.Config.Data
{
    public class MultiplierBombConfigData
    {
        public bool Enabled;

        public string TriggerSymbol;

        public int[] MultiplierValues;

        public int[] MultiplierWeights;

        public int[] SuperMultiplierValues;

        public int[] SuperMultiplierWeights;

        public Dictionary<string, string> MultiplierBombSymbolMap;

        public MultiplierBombConfigData()
        {
            Enabled = false;
            TriggerSymbol = null;
            MultiplierValues = null;
            MultiplierWeights = null;
            SuperMultiplierValues = null;
            SuperMultiplierWeights = null;
            MultiplierBombSymbolMap = null;
        }
    }
}
