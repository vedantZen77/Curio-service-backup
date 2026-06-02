using Anvil.Core.Engine.Configuration.Data;
using System;

namespace Anvil.GameLogic.Config.Data
{
    public class PlatformData
    {
        public int ModuleId;
        public bool HasAchievements;
        public bool HasFreeGames;
        public bool IsLocalProgressive;
        public bool IsProgressive;
        public string GameType;
    }

    public class BetData
    {
        public string ProfileType;
        public int Multiplier;
    }

    public class GameConfigData
    {
        public PlatformData Platform;
        public BetData Bet;
        public FeaturesConfigData Features;
        public StageConfigData[] StageConfig;
        public Max_waysConfigData[] MegaWaysConfig;
        public WildMultiplierConfigData WildMultiplierConfig;
        public FreeSpinMultiplierConfigData FreeSpinMultiplierConfig;
        public MultiplierBombConfigData MultiplierBombConfig;
        public CascadeGrowthConfigData CascadeGrowthConfig;
        public AnteBetConfigData AnteBetConfig;

        public GameConfigData()
        {
            // Don't initialize Bet here - let deserialization handle it
            // If Bet is null after deserialization, it will be initialized in GameConfig constructor
            Platform = new PlatformData();
            Features = new FeaturesConfigData();
            StageConfig = new StageConfigData[0];
            MegaWaysConfig = new Max_waysConfigData[0];
            WildMultiplierConfig = new WildMultiplierConfigData();
            FreeSpinMultiplierConfig = new FreeSpinMultiplierConfigData();
            MultiplierBombConfig = new MultiplierBombConfigData();
            CascadeGrowthConfig = new CascadeGrowthConfigData();
            AnteBetConfig = new AnteBetConfigData();
        }
    }
}
