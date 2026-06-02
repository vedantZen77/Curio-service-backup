using System;

namespace Anvil.GameLogic.Config.Data
{
    public class FreeSpinsConfigData
    {
        public string TriggerSymbol;
        public int RequiredSymbolCountForTrigger;
        public int FreeSpinsOnTrigger;
        public int ExtraFreeSpinsPerSymbolOnTrigger;
        public string Stage;

        // Optional secondary trigger support for tiered free spins (e.g., Super)
        public string SecondaryTriggerSymbol; // optional: specific symbol to count (e.g., "SuperScatter")
        public int MinimumSecondarySymbolCountForTrigger; // optional: minimum count when SecondaryTriggerSymbol is used

        // Optional density-based boosts for Super Free Spins
        public int[] InitialMultiplierValues;   // optional: values list (e.g., [1,2])
        public int[] InitialMultiplierWeights;  // optional: matching weights (e.g., [10,1])
        public int[] ExtraFreeSpinsWeights;     // optional: 10 weights for +1..+10
        


        // Optional fixed initial multiplier for a rule (e.g., Max FS = 100)
        public int InitialMultiplier;           // optional: if > 1, add (value-1) to initial multiplier

        // Optional flag: when true, trigger routes through FreeSpinsChoice bonus instead of immediate award
        public bool EnableChoice;

        public FreeSpinsConfigData()
        {
        }
    }
}