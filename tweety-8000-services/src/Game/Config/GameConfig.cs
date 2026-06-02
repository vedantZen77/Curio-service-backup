using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Serialization;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class GameConfig
    {
        private EngineConfiguration _engineConfig;

        private GameConfigData _data;

        private FeaturesConfig _featuresConfig;

        private CascadeGrowthConfig _cascadeGrowthConfig;

        private AnteBetConfig _anteBetConfig;

        private string _originalConfig;

        public GameStageConfig BaseGameStage
        {
            get;
        }

        public GameStageConfig FreeSpinsStage
        {
            get;
        }

        public InGameProgressItemConfig IGP_Name
        {
            get;
        }

        public int Multiplier
        {
            get;
        }

        public IReadOnlyList<StageConfig> StageConfigs
        {
            get;
        }

        public TokenConfig Token_Name
        {
            get;
        }

        public BetData BetConfig { get; }

        public GameConfig(EngineConfiguration engineConfig, string config)
        {
            GameConfigData gameConfigDatum = AnvilJson.DeserializeObject<GameConfigData>(config);
            this._data = gameConfigDatum;
            this._engineConfig = engineConfig;
            this._featuresConfig = new FeaturesConfig(gameConfigDatum.Features);
            this._cascadeGrowthConfig = new CascadeGrowthConfig(gameConfigDatum.CascadeGrowthConfig ?? new CascadeGrowthConfigData());
            this._anteBetConfig = new AnteBetConfig(gameConfigDatum.AnteBetConfig ?? new AnteBetConfigData());
            this._originalConfig = config;

            BetData betConfig = gameConfigDatum.Bet ?? new BetData();
            if (betConfig.Multiplier <= 0)
            {
                betConfig.Multiplier = 10;
            }
            this.BetConfig = betConfig;
            gameConfigDatum.Bet = betConfig;
            // Bonus registration is handled by the engine configuration layer; no explicit registration here
            
            // Validate Platform settings
            if (gameConfigDatum.Platform != null)
            {
                if (gameConfigDatum.Platform.HasFreeGames && gameConfigDatum.StageConfig == null)
                {
                    throw new ArgumentException("HasFreeGames is true but no StageConfig defined");
                }
            }

            // Store features for future validation
            if (gameConfigDatum.Features != null)
            {
                if (gameConfigDatum.Features.EnablePurchase)
                {
                    // For now, just log or validate it's false
                    // Future: implement purchase logic
                }
                if (gameConfigDatum.Features.EnableGamble)
                {
                    // For now, just log or validate it's false
                    // Future: implement gamble logic
                }
            }
            
            using (ConfigValidation configValidation = new ConfigValidation("GameConfig"))
            {
                StageConfig.Validate(engineConfig, gameConfigDatum.StageConfig, configValidation);
                Max_waysConfig.Validate(engineConfig, gameConfigDatum.MegaWaysConfig, configValidation);
                if (gameConfigDatum.WildMultiplierConfig != null)
                {
                    WildMultiplierConfig.Validate(engineConfig, gameConfigDatum.WildMultiplierConfig, configValidation);
                }
                if (gameConfigDatum.FreeSpinMultiplierConfig != null)
                {
                    FreeSpinMultiplierConfig.Validate(engineConfig, gameConfigDatum.FreeSpinMultiplierConfig, configValidation);
                }
                if (gameConfigDatum.MultiplierBombConfig != null)
                {
                    MultiplierBombConfig.Validate(engineConfig, gameConfigDatum.MultiplierBombConfig, configValidation);
                }
                if (gameConfigDatum.CascadeGrowthConfig != null)
                {
                    CascadeGrowthConfig.Validate(engineConfig, gameConfigDatum.CascadeGrowthConfig, configValidation);
                }
                if (gameConfigDatum.AnteBetConfig != null)
                {
                    AnteBetConfig.Validate(engineConfig, gameConfigDatum.AnteBetConfig, configValidation);
                }
            }
        }

        internal StageConfigModule ConfigureStageConfigModule()
        {
            return new StageConfigModule(this._engineConfig, this._data.StageConfig);
        }

        internal FreeSpinModule CreateFreeSpinModule()
        {
            return new FreeSpinModule(this._featuresConfig);
        }

        internal Max_waysModule CreateMax_WaysModule()
        {
            return new Max_waysModule(this._data.MegaWaysConfig);
        }

        internal WildMultiplierConfig CreateWildMultiplierConfig()
        {
            if (this._data.WildMultiplierConfig == null)
            {
                return new WildMultiplierConfig(this._engineConfig, new WildMultiplierConfigData());
            }
            return new WildMultiplierConfig(this._engineConfig, this._data.WildMultiplierConfig);
        }

        internal WildMultiplierModule CreateWildMultiplierModule()
        {
            return new WildMultiplierModule(this.CreateWildMultiplierConfig());
        }

        internal FreeSpinMultiplierConfig CreateFreeSpinMultiplierConfig()
        {
            if (this._data.FreeSpinMultiplierConfig == null)
            {
                return new FreeSpinMultiplierConfig(this._engineConfig, new FreeSpinMultiplierConfigData());
            }
            return new FreeSpinMultiplierConfig(this._engineConfig, this._data.FreeSpinMultiplierConfig);
        }

        internal FreeSpinMultiplierModule CreateFreeSpinMultiplierModule()
        {
            FreeSpinMultiplierConfig config = CreateFreeSpinMultiplierConfig();
            return new FreeSpinMultiplierModule(config);
        }

        internal MultiplierBombConfig CreateMultiplierBombConfig()
        {
            if (this._data.MultiplierBombConfig == null)
            {
                return new MultiplierBombConfig(this._engineConfig, new MultiplierBombConfigData());
            }
            return new MultiplierBombConfig(this._engineConfig, this._data.MultiplierBombConfig);
        }

        internal MultiplierBombModule CreateMultiplierBombModule()
        {
            MultiplierBombConfig config = CreateMultiplierBombConfig();
            return new MultiplierBombModule(config);
        }

        internal CascadeGrowthConfig GetCascadeGrowthConfig()
        {
            return this._cascadeGrowthConfig;
        }

        internal AnteBetConfig GetAnteBetConfig()
        {
            return this._anteBetConfig;
        }
    }
}