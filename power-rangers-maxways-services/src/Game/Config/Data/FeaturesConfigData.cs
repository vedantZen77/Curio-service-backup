using System;

namespace Anvil.GameLogic.Config.Data
{
    public class BuyFeatureWeightedDisplaySetData
    {
        public string[] Displays;
        public int[] Weights;

        public BuyFeatureWeightedDisplaySetData()
        {
        }
    }

    public class BuyFeatureOptionDisplayConfigData
    {
        public int BuyOptionId;
        public BuyFeatureWeightedDisplaySetData Entry;
        public BuyFeatureWeightedDisplaySetData FreeSpins;

        public BuyFeatureOptionDisplayConfigData()
        {
        }
    }

    public class BuyFeatureDisplayConfigData
    {
        public BuyFeatureWeightedDisplaySetData DefaultEntry;
        public BuyFeatureWeightedDisplaySetData DefaultFreeSpins;
        public BuyFeatureOptionDisplayConfigData[] Options;

        public BuyFeatureDisplayConfigData()
        {
        }
    }

    public class FeaturesConfigData
    {
        public bool FreeSpins;
        public bool EnableGamble;
        public bool EnableModeItems;
        public bool EnablePersistenceProtection;
        public bool EnablePurchase;
        public bool EnablePurchaseCostModification;
        public bool EnableReelLocking;
        public bool ForceModeItems;
        public bool IsScriptless;
        public BuyFeatureDisplayConfigData BuyFeatureDisplayConfig;

        public FeaturesConfigData()
        {
        }
    }
}