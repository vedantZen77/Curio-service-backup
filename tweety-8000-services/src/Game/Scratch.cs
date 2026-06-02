using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic
{
    internal class Scratch
    {
        public int NumScatterSymbolsReplaced
        {
            get;
            set;
        }

        public int WildMultiplierProcessedPayoutCount
        {
            get;
            set;
        }

        public int CurrentWildMultiplier
        {
            get;
            set;
        }

        public int WildMultiplierDelta
        {
            get;
            set;
        }

        public string SelectedFreeSpinMultiplierFamilyKey
        {
            get;
            set;
        }

        public List<int> SelectedFreeSpinMultiplierFamily
        {
            get;
            set;
        }


        public int AppliedWildMultiplier { get; set; }

        public Dictionary<int, int> MultiplierBombPositions { get; set; }

        public int MultiplierBombAppliedTotal { get; set; }

        public long MultiplierBombAccumulatedWin { get; set; }

        /// <summary>When true, <see cref="MultiplierBombModule"/> skips emitting the bonus payout row (unit tests with partial GameState).</summary>
        public bool SuppressMultiplierBombPayoutForUnitTest { get; set; }

        public Scratch()
        {
            this.CurrentWildMultiplier = 1;
            this.WildMultiplierDelta = 0;

            this.AppliedWildMultiplier = 1;
            this.MultiplierBombPositions = new Dictionary<int, int>();
            this.MultiplierBombAppliedTotal = 0;
            this.MultiplierBombAccumulatedWin = 0;
        }
    }
}