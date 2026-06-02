using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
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

        private string _originalConfig;
        private readonly Dictionary<int, WeightedSet<string>> _buyFeatureEntrySelectors;
        private readonly Dictionary<int, WeightedSet<string>> _buyFeatureFreeSpinSelectors;
        private readonly WeightedSet<string> _defaultBuyFeatureEntrySelector;
        private readonly WeightedSet<string> _defaultBuyFeatureFreeSpinSelector;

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
            this._originalConfig = config;
            this._buyFeatureEntrySelectors = new Dictionary<int, WeightedSet<string>>();
            this._buyFeatureFreeSpinSelectors = new Dictionary<int, WeightedSet<string>>();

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
                if (gameConfigDatum.CascadeGrowthConfig != null)
                {
                    CascadeGrowthConfig.Validate(engineConfig, gameConfigDatum.CascadeGrowthConfig, configValidation);
                }
            }

            this._defaultBuyFeatureEntrySelector = CreateWeightedDisplaySet(this._engineConfig, gameConfigDatum.Features?.BuyFeatureDisplayConfig?.DefaultEntry, "Features.BuyFeatureDisplayConfig.DefaultEntry", required: false);
            this._defaultBuyFeatureFreeSpinSelector = CreateWeightedDisplaySet(this._engineConfig, gameConfigDatum.Features?.BuyFeatureDisplayConfig?.DefaultFreeSpins, "Features.BuyFeatureDisplayConfig.DefaultFreeSpins", required: false);

            BuyFeatureOptionDisplayConfigData[] optionConfigs = gameConfigDatum.Features?.BuyFeatureDisplayConfig?.Options;
            if (optionConfigs != null)
            {
                for (int i = 0; i < optionConfigs.Length; i++)
                {
                    BuyFeatureOptionDisplayConfigData optionConfig = optionConfigs[i];
                    if (optionConfig == null)
                    {
                        continue;
                    }

                    string optionPath = string.Concat("Features.BuyFeatureDisplayConfig.Options[", i.ToString(), "]");
                    WeightedSet<string> entrySet = CreateWeightedDisplaySet(this._engineConfig, optionConfig.Entry, string.Concat(optionPath, ".Entry"), required: false);
                    WeightedSet<string> freeSpinSet = CreateWeightedDisplaySet(this._engineConfig, optionConfig.FreeSpins, string.Concat(optionPath, ".FreeSpins"), required: false);

                    if (entrySet != null)
                    {
                        this._buyFeatureEntrySelectors[optionConfig.BuyOptionId] = entrySet;
                    }
                    if (freeSpinSet != null)
                    {
                        this._buyFeatureFreeSpinSelectors[optionConfig.BuyOptionId] = freeSpinSet;
                    }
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

        internal CascadeGrowthConfig GetCascadeGrowthConfig()
        {
            return this._cascadeGrowthConfig;
        }

        internal string SelectBuyFeatureEntryDisplay(int buyOptionId, IRandom rng)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }

            if (this._buyFeatureEntrySelectors.TryGetValue(buyOptionId, out WeightedSet<string> optionSelector))
            {
                return optionSelector.GetItem(rng, "buy-feature-entry-display");
            }
            if (this._defaultBuyFeatureEntrySelector != null)
            {
                return this._defaultBuyFeatureEntrySelector.GetItem(rng, "buy-feature-entry-display-default");
            }
            return null;
        }

        internal string SelectBuyFeatureFreeSpinDisplay(int buyOptionId, IRandom rng)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }

            if (this._buyFeatureFreeSpinSelectors.TryGetValue(buyOptionId, out WeightedSet<string> optionSelector))
            {
                return optionSelector.GetItem(rng, "buy-feature-freespin-display");
            }
            if (this._defaultBuyFeatureFreeSpinSelector != null)
            {
                return this._defaultBuyFeatureFreeSpinSelector.GetItem(rng, "buy-feature-freespin-display-default");
            }
            return null;
        }

        private static WeightedSet<string> CreateWeightedDisplaySet(EngineConfiguration engineConfig, BuyFeatureWeightedDisplaySetData data, string path, bool required)
        {
            if (data == null)
            {
                if (required)
                {
                    throw new ArgumentException(string.Concat(path, " is required."));
                }
                return null;
            }

            if (data.Displays == null || data.Weights == null || data.Displays.Length == 0 || data.Weights.Length == 0)
            {
                throw new ArgumentException(string.Concat(path, " must define non-empty Displays and Weights."));
            }
            if (data.Displays.Length != data.Weights.Length)
            {
                throw new ArgumentException(string.Concat(path, " Displays and Weights lengths must match."));
            }

            List<string> displays = new List<string>(data.Displays.Length);
            List<uint> weights = new List<uint>(data.Weights.Length);
            ulong total = 0;
            for (int i = 0; i < data.Displays.Length; i++)
            {
                string displayName = data.Displays[i];
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    throw new ArgumentException(string.Concat(path, ".Displays[", i.ToString(), "] cannot be empty."));
                }

                DisplayConfig displayConfig = engineConfig.Displays.Get(displayName);
                if (displayConfig == null)
                {
                    throw new ArgumentException(string.Concat(path, ".Displays[", i.ToString(), "] references unknown display [", displayName, "]."));
                }

                int rawWeight = data.Weights[i];
                if (rawWeight < 0)
                {
                    throw new ArgumentException(string.Concat(path, ".Weights[", i.ToString(), "] must be non-negative."));
                }

                uint weight = (uint)rawWeight;
                displays.Add(displayConfig.Name);
                weights.Add(weight);
                total += weight;
            }

            if (total == 0)
            {
                throw new ArgumentException(string.Concat(path, " must have at least one weight > 0."));
            }

            return new WeightedSet<string>(displays, weights);
        }
    }
}