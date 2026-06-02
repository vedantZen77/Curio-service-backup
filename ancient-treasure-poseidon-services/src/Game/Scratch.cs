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


        public Scratch()
        {
            this.CurrentWildMultiplier = 1;
        }
    }
}