using System;
using System.Collections.Generic;

namespace Anvil.GameLogic.Config.Data
{
    public class StageConfigData
    {
        public string Stage;
        public int MultiplierIncreaseValuePerCollapse;
        public FreeSpinsConfigData FreeSpins;
        public FreeSpinsConfigData[] FreeSpinsList; // optional list-based configuration for multiple free-spin tiers
        public string ScatterSymbolToReplace;
        public string[] ScatterSymbolProgression;

        // Optional scatter payout configuration: count-based payouts (e.g., 3->3x, 4->10x)
        public ScatterPayoutData[] ScatterPayouts;



        // Optional Max Win configuration for free-spin stages
        public MaxWinConfigData MaxWin;

        public StageConfigData()
        {
        }
    }

    public class ScatterPayoutData
    {
        public string TriggerSymbol; // optional symbol override for payouts
        public int Count;       // number of scatters required
        public int Multiplier;  // multiplier on bet (e.g., 3 = 3x bet)

        public ScatterPayoutData()
        {
        }
    }



    public class MaxWinConfigData
    {
        public bool Enabled;
        public long NormalMultiplier;
        public long AnteMultiplier;
        // Legacy fallback. If new fields are missing, this value applies to both normal and ante modes.
        public long Multiplier;

        public MaxWinConfigData()
        {
            Enabled = false;
            NormalMultiplier = 0;
            AnteMultiplier = 0;
            Multiplier = 0;
        }
    }
}