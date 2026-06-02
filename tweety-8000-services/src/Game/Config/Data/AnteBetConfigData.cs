using System;

namespace Anvil.GameLogic.Config.Data
{
    public class AnteBetConfigData
    {
        public bool Enable;
        public int Multiplier;
        /// <summary>Reel set names for ante mode (e.g. ReelSet8, ReelSet9) with higher scatter density.</summary>
        public string[] AnteReelSetNames;
        /// <summary>Weights for each entry in AnteReelSetNames (same length).</summary>
        public int[] AnteReelSetWeights;
        /// <summary>Reel set names for free spins entered through ante mode.</summary>
        public string[] AnteFreeSpinReelSetNames;
        /// <summary>Weights for each entry in AnteFreeSpinReelSetNames (same length).</summary>
        public int[] AnteFreeSpinReelSetWeights;

        public AnteBetConfigData()
        {
            Enable = false;
            Multiplier = 20;
            AnteReelSetNames = new[] { "ReelSet8", "ReelSet9" };
            AnteReelSetWeights = new[] { 50, 50 };
            AnteFreeSpinReelSetNames = Array.Empty<string>();
            AnteFreeSpinReelSetWeights = Array.Empty<int>();
        }
    }
}
