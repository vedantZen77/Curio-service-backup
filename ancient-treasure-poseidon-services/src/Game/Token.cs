using System;

namespace Anvil.GameLogic
{
    internal enum Token
    {
        DensityType = 1,
        WildMultiplier = 2,
        PendingFreeSpinsStage = 5,

        FreeSpinMaxWinHit = 16,
        FreeSpinMaxWinTotal = 17,
        FreeSpinMaxWinCapValue = 18,
        BuyFeatureActive = 19,
        BuyFeatureOptionId = 20,
        JackpotWildCounter = 21,
        CumulativeWildCounter = 23,
        JackpotTriggered = 24,
        JackpotType = 25
    }
}