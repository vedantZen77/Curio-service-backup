using Anvil.GameLogic.Config.Data;
using System;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class FeaturesConfig
    {
        public bool FreeSpinsEnabled
        {
            get;
        }

        public FeaturesConfig(FeaturesConfigData data)
        {
            this.FreeSpinsEnabled = data.FreeSpins;
        }
    }
}