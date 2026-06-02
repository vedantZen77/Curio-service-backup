using Anvil.Core.Engine;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;


namespace Anvil.GameLogic
{
    public class GameLogic : GameLogicBase
    {
        private GameConfig _config;

        private Anvil.GameLogic.StageConfigModule StageConfigModule;

        private Anvil.GameLogic.FreeSpinModule FreeSpinModule;

        private Anvil.GameLogic.Max_waysModule Max_waysModule;

        private Anvil.GameLogic.WildMultiplierModule WildMultiplierModule;



        private Anvil.GameLogic.FreeSpinMultiplierModule FreeSpinMultiplierModule;
        private Anvil.GameLogic.MultiplierBombModule MultiplierBombModule;
        private AnteBetAdjustment _anteBetAdjustment;
        private string _currentStageName;
        private bool _isMaxWinStageActive;

        private static readonly string[] FreeSpinRemainingMembers = { "Remaining", "remaining", "RemainingSpins", "SpinsRemaining" };
        private static readonly string[] FreeSpinPendingMembers = { "Pending", "pending", "PendingSpins" };
        private static readonly string[] FreeSpinForfeitMembers = { "Forfeit", "forfeit", "Forfeited" };
        private static readonly string[] FreeSpinTotalForfeitMembers = { "TotalForfeit", "totalForfeit", "TotalForfeited" };
        private static readonly string[] FreeSpinQueueKeywords = { "Queue", "queue", "Spins", "spins", "Entries", "entries", "Award", "awards", "List" };

        public GameLogic()
        {
            _currentStageName = null;
            _isMaxWinStageActive = false;
        }

        public override void ConfigureLogic(string config)
        {
            this._config = new GameConfig(base.Config, config);
            this.StageConfigModule = this._config.ConfigureStageConfigModule();
            this.FreeSpinModule = this._config.CreateFreeSpinModule();
            this.Max_waysModule = this._config.CreateMax_WaysModule();
            this.WildMultiplierModule = this._config.CreateWildMultiplierModule();

            this.FreeSpinMultiplierModule = this._config.CreateFreeSpinMultiplierModule();  // Updated method call
            this.MultiplierBombModule = this._config.CreateMultiplierBombModule();
            this._anteBetAdjustment = new AnteBetAdjustment(this._config.GetAnteBetConfig(), this._config.BetConfig);
        }

        public override object CreateEventScratchState()
        {
            return new Scratch();
        }

        public override IPayoutProcessor DeterminePayoutProcessor(IGameEventData evt, GameState st, PayoutProcessorConfig config)
        {
            if (config == null || config.IsCustom)
                return base.DeterminePayoutProcessor(evt, st, config);

            bool suppressPaytableScatter = IsFreeSpinStage(st?.Stage?.Name);
            return new ClusterPayoutProcessor(config, suppressPaytableScatter);
        }

        public override IDisplayGenerator DetermineDisplayGenerator(IGameEventData evt, GameState st, DisplayGeneratorConfig config)
        {
            // Use ReelSet8 or ReelSet9 when buy feature is active (token set in OnPurchase, cleared after buy spin in OnSpinPrePayout)
            // Retrieve the stored selection from InGameProgress to ensure consistency across cascades
            if (st != null && st.Tokens.Get(Token.BuyFeatureActive) == 1L)
            {
                string buyFeatureDisplayName = "ReelSet8"; // Default fallback
                
                // Check if specific ReelSet was selected
                if (st.InGameProgress != null)
                {
                    try 
                    {
                         string selected = st.InGameProgress.Get("BuyFeatureReelSet");
                         if (!string.IsNullOrEmpty(selected))
                         {
                             buyFeatureDisplayName = selected;
                         }
                    }
                    catch {}
                }

                DisplayConfig displayConfig = base.Config.Displays.Get(buyFeatureDisplayName);
                if (displayConfig != null)
                {
                    // System.Diagnostics.Debug.WriteLine($"[BuyFeature] Using Display: {buyFeatureDisplayName}");
                    DisplayGeneratorConfig selectedConfig = new DisplayGeneratorConfig(displayConfig);
                    CascadeGrowthConfig cascadeGrowthConfig = this._config?.GetCascadeGrowthConfig();
                    return new DynamicCascadeGenerator(selectedConfig, cascadeGrowthConfig);
                }
                throw new Exception($"Buy feature is active but display '{buyFeatureDisplayName}' was not found in configuration.");
            }

            // Test data has priority regardless of ante bet mode (same pattern as ModifyDisplaySeed: test data keys by display name + "seed").
            // If test data specifies a display (Display/name or a display section with "seed"), use it and skip ante reel selection.
            if (st != null && TryGetDisplayNameFromTestData(st, out string testDisplayName))
            {
                DisplayConfig displayConfig = base.Config.Displays.Get(testDisplayName);
                if (displayConfig != null)
                {
                    CascadeGrowthConfig cascadeGrowthConfig = this._config?.GetCascadeGrowthConfig();
                    return new DynamicCascadeGenerator(new DisplayGeneratorConfig(displayConfig), cascadeGrowthConfig);
                }
            }

            AnteBetConfig anteConfig = _config?.GetAnteBetConfig();
            if (st != null && st.InGameProgress != null &&
                st.InGameProgress.Get("AnteModeActive") == "1" &&
                evt?.EventType == GameEventType.FreeSpin && st?.Stage?.Name == "FreeSpins" &&
                anteConfig != null && anteConfig.Enable &&
                anteConfig.AnteFreeSpinReelSetNames != null && anteConfig.AnteFreeSpinReelSetNames.Count > 0 &&
                anteConfig.AnteFreeSpinReelSetWeights != null && anteConfig.AnteFreeSpinReelSetWeights.Count == anteConfig.AnteFreeSpinReelSetNames.Count)
            {
                string[] names = anteConfig.AnteFreeSpinReelSetNames.ToArray();
                uint[] weights = anteConfig.AnteFreeSpinReelSetWeights.ToArray();
                var anteFreeSpinSet = new WeightedSet<string>(names, weights);
                string selectedName = anteFreeSpinSet.GetItem(base.Rng, "AnteFreeSpinReelSetSelection");
                DisplayConfig displayConfig = base.Config.Displays.Get(selectedName);
                if (displayConfig != null)
                {
                    CascadeGrowthConfig cascadeGrowthConfig = this._config.GetCascadeGrowthConfig();
                    return new DynamicCascadeGenerator(new DisplayGeneratorConfig(displayConfig), cascadeGrowthConfig);
                }
            }

            // Ante Bet: when Enable and spin request has mode=1 (ante), use configurable reel sets (dense scatter) from AnteBetConfig.
            // When Enable and mode=0, or Enable false, use engine selection (ReelSet 1–9).
            if (evt?.EventType == GameEventType.Spin && st != null && st.Stage != null && st.Stage.Name == "BaseGame" &&
                anteConfig != null && anteConfig.Enable && AnteBetAdjustment.IsAnteMode(evt) &&
                anteConfig.AnteReelSetNames != null && anteConfig.AnteReelSetNames.Count > 0 &&
                anteConfig.AnteReelSetWeights != null && anteConfig.AnteReelSetWeights.Count == anteConfig.AnteReelSetNames.Count)
            {
                string[] names = anteConfig.AnteReelSetNames.ToArray();
                uint[] weights = anteConfig.AnteReelSetWeights.ToArray();
                var anteReelSetWeighted = new WeightedSet<string>(names, weights);
                string selectedName = anteReelSetWeighted.GetItem(base.Rng, "AnteReelSetSelection");
                DisplayConfig displayConfig = base.Config.Displays.Get(selectedName);
                if (displayConfig != null)
                {
                    CascadeGrowthConfig cascadeGrowthConfig = this._config.GetCascadeGrowthConfig();
                    return new DynamicCascadeGenerator(new DisplayGeneratorConfig(displayConfig), cascadeGrowthConfig);
                }
            }

            // Fall back to default behavior (weighted selection or default display)
            // Ante OFF or not base spin: engine selects from ReelSet 1–9 as normal.
            if (config != null)
            {
                CascadeGrowthConfig cascadeGrowthConfig = this._config?.GetCascadeGrowthConfig();
                return new DynamicCascadeGenerator(config, cascadeGrowthConfig);
            }
            return base.DetermineDisplayGenerator(evt, st, config);
        }


        public override void ModifyDisplaySeed(IGameEventData evt, GameState st, DisplayGeneratorConfig config, int[][] seed)
        {
            this.Max_waysModule.ModifyDisplaySeed(st, base.Rng, config, seed);
        }

        /// <summary>
        /// Ante bet and buy feature are mutually exclusive: reject purchase before wager or buy state changes.
        /// </summary>
        private void EnsurePurchaseAllowedForAnteBet(IGameEventData evt)
        {
            if (evt == null || evt.EventType != GameEventType.Purchase)
            {
                return;
            }

            if (_config != null && _config.GetAnteBetConfig().Enable && AnteBetAdjustment.IsAnteMode(evt))
            {
                throw new AnvilRuntimeException("Purchase is not allowed while ante bet mode is active.", null);
            }
        }

        public override void OnPurchase(IGameEventData evt, GameState st)
        {
            EnsurePurchaseAllowedForAnteBet(evt);

            // Store which purchase option was selected
            if (st?.Purchase != null)
            {
                st.Tokens.Set(Token.BuyFeatureActive, 1L);
                st.Tokens.Set(Token.BuyFeatureOptionId, (long)st.Purchase.Id);
                
                // Randomly select ReelSet8 or ReelSet9 for this purchase session
                // 50/50 probability
                // Use WeightedSet to select 0 or 1 deterministically with st.Rng (IRandom)
                WeightedSet<int> coinFlip = new WeightedSet<int>(new[] { 0, 1 }, new[] { 1u, 1u });
                int selection = coinFlip.GetItem(base.Rng, "BuyFeatureReelSetSelection");
                string selectedReelSet = (selection == 0) ? "ReelSet8" : "ReelSet9";
                
                // Store in InGameProgress so it persists for re-spins/cascades/triggers within this session
                if (st.InGameProgress != null)
                {
                    st.InGameProgress.Set("BuyFeatureReelSet", selectedReelSet);
                    // System.Diagnostics.Debug.WriteLine($"[BuyFeature] Selected Display: {selectedReelSet}");

                    // When the 2nd purchase option (index 1) is selected, enable double multiplier
                    // for every win during the free spins session
                    st.InGameProgress.Set("BuySuperFreeSpins", st.Purchase.Id == 1 ? "1" : "0");
                }
            }
        }

        public override void ExecuteMethod(IGameEventData evt, GameState st, string method, params object[] parameters)
        {
            IReadOnlyList<string> data = ExtractEffectData(parameters);
            switch (method)
            {
                case "AwardStandardFreeSpins":
                case "AwardSuperFreeSpins":
                    // Enhanced free spins now route through the standard free spins flow.
                    this.ExecuteStandardFreeSpins(st);
                    return;
                default:
                    base.ExecuteMethod(evt, st, method, parameters);
                    return;
            }
        }

        public override void OnDisplayGenerated(IGameEventData evt, GameState st)
        {
            this.UpdateScatterSymbols(st);

            if (evt.EventType == GameEventType.FreeSpin && IsFreeSpinStage(st?.Stage?.Name))
            {
                this.MultiplierBombModule.TrackBombs(st, base.Rng);
                this.MultiplierBombModule.ReplaceSymbolsWithMultiplierIdentity(st);
            }
        }

        public override void OnCollapseDisplayGenerated(IGameEventData evt, GameState st)
        {
            this.EnforceCascadeSafeZone(st);
            this.UpdateScatterSymbols(st);

            if (evt.EventType == GameEventType.FreeSpin && IsFreeSpinStage(st?.Stage?.Name))
            {
                this.MultiplierBombModule.TrackBombs(st, base.Rng);
                this.MultiplierBombModule.ReplaceSymbolsWithMultiplierIdentity(st);
            }
        }

        public override void OnEventStart(IGameEventData evt, GameState st)
        {
            EnsurePurchaseAllowedForAnteBet(evt);

            if (evt != null && _anteBetAdjustment != null &&
                (evt.EventType == GameEventType.Spin || evt.EventType == GameEventType.Purchase))
            {
                // When AnteBetConfig.Enable: expect mode from spin request (ModeItems 0=ante off, 1=ante on). When disabled, never scale.
                bool isAnteRequest = _config != null && _config.GetAnteBetConfig().Enable && AnteBetAdjustment.IsAnteMode(evt);
                if (st?.InGameProgress != null)
                {
                    st.InGameProgress.Set("AnteModeActive", isAnteRequest ? "1" : "0");
                }
                _anteBetAdjustment.ApplyToState(st, isAnteRequest);
            }

            this.HandleStageTransition(st);

            this.Max_waysModule.ClearTransientTokenValues(st);
            this.WildMultiplierModule.Reset(st);
            
                // Reset free spin multiplier for each free spin event
                this.FreeSpinMultiplierModule.Reset(st);  // Updated method call
                this.MultiplierBombModule.Reset(st);

            
            if (evt.EventType == GameEventType.FreeSpin)
            {
                st?.Tokens?.Set(Token.BaseGameMaxWinSpinTotal, 0L);
            }

            if (evt.EventType == GameEventType.Spin && st.Stage.Name == "BaseGame")
            {
                // Clear BuySuperFreeSpins on BaseGame spin to prevent leaking into normal gameplay
                if (st.InGameProgress != null)
                {
                    st.InGameProgress.Set("BuySuperFreeSpins", "0");
                }
            }
        }

        public override void OnSpinPrePayout(IGameEventData evt, GameState st)
        {
            StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
            
            // Check if this is a buy feature spin
            if (st.Tokens.Get(Token.BuyFeatureActive) > 0)
            {
                // Clear the buy feature flag and option ID
                st.Tokens.Set(Token.BuyFeatureActive, 0L);
                st.Tokens.Set(Token.BuyFeatureOptionId, 0L);
            }
            
            // Normal free spin trigger logic
            // Evaluate multi-tier free spins using the stage's configured rules
            bool triggered;
            if (!this.FreeSpinModule.TryTrigger(evt, st, stageConfig, base.Rng))
            {
                // Fallback to legacy single-config trigger if needed
                triggered = this.FreeSpinModule.TryTrigger(evt, st, stageConfig.FreeSpinsConfig);
            }
            else
            {
                triggered = true;
            }

            if (triggered)
            {
                TrySeedBaseTriggerIntoMaxWinTotal(evt, st);
            }
        }

        public override void OnSpinRoundComplete(IGameEventData evt, GameState st)
        {
            if (evt.EventType == GameEventType.FreeSpin)
            {
                StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
                this.FreeSpinModule.UpdateMultiplier(st, stageConfig, st.GetPayouts());
                // Process free spin multiplier after updating multiplier from collapses
                this.FreeSpinMultiplierModule.ProcessWins(st, base.Rng, st.GetPayouts());  // Updated method call
                this.MultiplierBombModule.ApplyMultiplierBombs(st, st.GetPayouts());
                this.ApplyFreeSpinMaxWin(st);
            }
            else if (evt.EventType == GameEventType.Spin && st.Stage.Name == "BaseGame")
            {
                // Process wild multiplier for base game spins
                this.WildMultiplierModule.ProcessWins(st, base.Rng, st.GetPayouts());
                this.ApplyBaseGameMaxWin(st);
            }
        }

        /// <summary>
        /// FreeSpins and SuperFreeSpins stages: no pay-table scatter cash; multiplier bombs apply.
        /// </summary>
        private static bool IsFreeSpinStage(string stageName)
        {
            if (string.IsNullOrEmpty(stageName))
            {
                return false;
            }

            return string.Equals(stageName, "FreeSpins", StringComparison.OrdinalIgnoreCase)
                || string.Equals(stageName, "SuperFreeSpins", StringComparison.OrdinalIgnoreCase);
        }

        private void HandleStageTransition(GameState st)
        {
            string stageName = st?.Stage?.Name;
            bool hasMaxWin = HasStageMaxWin(st);

            if (string.Equals(stageName, _currentStageName, StringComparison.Ordinal) && hasMaxWin == _isMaxWinStageActive)
            {
                return;
            }

            _currentStageName = stageName;

            if (hasMaxWin)
            {
                bool preserveTotals = _isMaxWinStageActive && IsFreeSpinStage(stageName);
                InitializeFreeSpinMaxWin(st, preserveTotals: preserveTotals);
                _isMaxWinStageActive = true;
            }
            else
            {
                ResetFreeSpinMaxWin(st);
                _isMaxWinStageActive = false;
            }
        }

        private bool HasStageMaxWin(GameState st)
        {
            if (st == null)
            {
                return false;
            }

            try
            {
                StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
                return stageConfig?.MaxWinConfig?.Enabled == true;
            }
            catch
            {
                return false;
            }
        }

        private void InitializeFreeSpinMaxWin(GameState st, bool preserveTotals)
        {
            StageConfig stageConfig = null;
            try
            {
                stageConfig = this.StageConfigModule.GetStageConfig(st);
            }
            catch
            {
                stageConfig = null;
            }

            MaxWinConfig maxWinConfig = stageConfig?.MaxWinConfig;
            if (maxWinConfig == null || !maxWinConfig.Enabled)
            {
                if (!preserveTotals)
                {
                    ResetFreeSpinMaxWin(st);
                }
                return;
            }

            long baseWager = GetBaseWagerForMaxWin(st);
            bool isAnteMode = IsAnteModeActive(st);
            long cap = maxWinConfig.CalculateCap(baseWager, isAnteMode);
            if (cap <= 0)
            {
                if (!preserveTotals)
                {
                    ResetFreeSpinMaxWin(st);
                }
                return;
            }

            long existingTotal = preserveTotals ? st.Tokens.Get(Token.FreeSpinMaxWinTotal) : 0L;
            st.Tokens.Set(Token.FreeSpinMaxWinHit, 0L);
            st.Tokens.Set(Token.FreeSpinMaxWinTotal, existingTotal);
            st.Tokens.Set(Token.FreeSpinMaxWinCapValue, cap);
        }

        private void TrySeedBaseTriggerIntoMaxWinTotal(IGameEventData evt, GameState st)
        {
            if (evt?.EventType != GameEventType.Spin || !string.Equals(st?.Stage?.Name, "BaseGame", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (st?.Tokens == null || st.Tokens.Get(Token.FreeSpinMaxWinBaseSeedApplied) > 0)
            {
                return;
            }

            if (!HasAnyFreeSpinStageMaxWin())
            {
                return;
            }

            long triggerEventPayout = GetEventPayoutForMaxWin(st, preferFinancialIfGreater: true);
            if (triggerEventPayout <= 0)
            {
                return;
            }

            long existingTotal = Math.Max(0L, st.Tokens.Get(Token.FreeSpinMaxWinTotal));
            st.Tokens.Set(Token.FreeSpinMaxWinTotal, existingTotal + triggerEventPayout);
            st.Tokens.Set(Token.FreeSpinMaxWinBaseSeedApplied, 1L);
        }

        private bool HasAnyFreeSpinStageMaxWin()
        {
            return IsMaxWinEnabledForStage("FreeSpins")
                   || IsMaxWinEnabledForStage("SuperFreeSpins");
        }

        private bool IsMaxWinEnabledForStage(string stageName)
        {
            if (string.IsNullOrWhiteSpace(stageName))
            {
                return false;
            }

            try
            {
                StageConfig config = this.StageConfigModule.GetStageConfig(stageName);
                return config?.MaxWinConfig?.Enabled == true;
            }
            catch
            {
                return false;
            }
        }

        private static long GetBaseWagerForMaxWin(GameState st)
        {
            if (st?.Bet != null && st.Bet.TotalWager > 0)
            {
                return st.Bet.TotalWager;
            }
            if (st?.Financials?.EventWager > 0)
            {
                return st.Financials.EventWager;
            }
            if (st?.Bet != null && st.Bet.BaseWager > 0)
            {
                return st.Bet.BaseWager;
            }
            return 0;
        }

        private static void ResetFreeSpinMaxWin(GameState st)
        {
            st?.Tokens?.Set(Token.FreeSpinMaxWinHit, 0L);
            st?.Tokens?.Set(Token.FreeSpinMaxWinTotal, 0L);
            st?.Tokens?.Set(Token.FreeSpinMaxWinCapValue, 0L);
            st?.Tokens?.Set(Token.FreeSpinMaxWinBaseSeedApplied, 0L);
        }

        private void ApplyFreeSpinMaxWin(GameState st)
        {
            if (st?.Tokens == null)
            {
                return;
            }

            if (!_isMaxWinStageActive)
            {
                return;
            }

            long cap = st.Tokens.Get(Token.FreeSpinMaxWinCapValue);
            if (cap <= 0)
            {
                return;
            }

            long spinWin = GetEventPayoutForMaxWin(st, preferFinancialIfGreater: true);
            if (spinWin <= 0)
            {
                return;
            }

            long previousTotal = st.Tokens.Get(Token.FreeSpinMaxWinTotal);
            long newTotal = previousTotal + spinWin;

            if (newTotal >= cap)
            {
                long allowableThisSpin = Math.Max(0, cap - previousTotal);
                long overflow = Math.Max(0, newTotal - cap);

                if (overflow > 0)
                {
                    ReducePayoutsBy(st, overflow);
                    AdjustFinancialsForOverflow(st, overflow);
                    spinWin = allowableThisSpin;
                }

                st.Tokens.Set(Token.FreeSpinMaxWinTotal, cap);
                ForceEndFreeSpins(st, cap);
            }
            else
            {
                st.Tokens.Set(Token.FreeSpinMaxWinTotal, newTotal);
            }
        }

        private void ApplyBaseGameMaxWin(GameState st)
        {
            if (st?.Stage == null || st.Tokens == null || !string.Equals(st.Stage.Name, "BaseGame", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            StageConfig stageConfig;
            try
            {
                stageConfig = this.StageConfigModule.GetStageConfig(st);
            }
            catch
            {
                return;
            }

            MaxWinConfig maxWinConfig = stageConfig?.MaxWinConfig;
            if (maxWinConfig == null || !maxWinConfig.Enabled)
            {
                return;
            }

            long baseWager = GetBaseWagerForMaxWin(st);
            long cap = maxWinConfig.CalculateCap(baseWager, IsAnteModeActive(st));
            if (cap <= 0)
            {
                return;
            }

            long cascadeWin = GetEventPayoutForMaxWin(st, preferFinancialIfGreater: false);
            if (cascadeWin <= 0)
            {
                return;
            }

            long spinRunningTotal = Math.Max(0L, st.Tokens.Get(Token.BaseGameMaxWinSpinTotal));
            long remainingAllowed = Math.Max(0L, cap - spinRunningTotal);
            long allowedThisCascade = Math.Min(cascadeWin, remainingAllowed);
            long overflow = Math.Max(0L, cascadeWin - allowedThisCascade);

            if (overflow > 0)
            {
                ReducePayoutsBy(st, overflow);
                AdjustFinancialsForOverflow(st, overflow);
            }

            long updatedRunningTotal = Math.Min(cap, spinRunningTotal + allowedThisCascade);
            st.Tokens.Set(Token.BaseGameMaxWinSpinTotal, updatedRunningTotal);

            // If base-trigger payout was seeded into free-spin total before base cap clamp,
            // remove any overflow so free-spin max-win tracking stays financially consistent.
            if (overflow > 0 && st.Tokens.Get(Token.FreeSpinMaxWinBaseSeedApplied) > 0)
            {
                long seededTotal = Math.Max(0L, st.Tokens.Get(Token.FreeSpinMaxWinTotal) - overflow);
                st.Tokens.Set(Token.FreeSpinMaxWinTotal, seededTotal);
            }
        }

        private static bool IsAnteModeActive(GameState st)
        {
            try
            {
                return string.Equals(st?.InGameProgress?.Get("AnteModeActive"), "1", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private void ForceEndFreeSpins(GameState st, long cappedTotal)
        {
            if (st == null)
            {
                return;
            }

            st.Tokens.Set(Token.FreeSpinMaxWinHit, 1L);
            _isMaxWinStageActive = false;

            bool forfeited = ForfeitRemainingFreeSpins(st);
            if (!forfeited)
            {
                TrySetFreeSpinsRemaining(st, 0);
            }
        }

        private static void TrySetFreeSpinsRemaining(GameState st, int remaining)
        {
            try
            {
                if (!TryGetFreeSpinsState(st, out object stageState, out object freeSpinsState))
                {
                    return;
                }

                TrySetMemberValueWithFallback(freeSpinsState, remaining, FreeSpinRemainingMembers);
                TrySetMemberValueWithFallback(freeSpinsState, 0, FreeSpinPendingMembers);

                TrySetMemberValueWithFallback(stageState, remaining, FreeSpinRemainingMembers);
                TrySetMemberValueWithFallback(stageState, 0, FreeSpinPendingMembers);

                CommitFreeSpinsState(stageState, freeSpinsState);
                ClearFreeSpinQueues(freeSpinsState);
                ClearFreeSpinQueues(stageState);
                ClearFreeSpinQueues(st?.Stage);
                ForceCompleteStageState(stageState);
            }
            catch
            {
            }
        }

        private static bool SetMemberValue(object target, string memberName, object value)
        {
            if (target == null || string.IsNullOrEmpty(memberName))
            {
                return false;
            }

            Type targetType = target.GetType();
            PropertyInfo property = targetType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null && property.CanWrite)
            {
                try
                {
                    object converted = Convert.ChangeType(value, property.PropertyType);
                    property.SetValue(target, converted);
                    return true;
                }
                catch
                {
                }
            }

            FieldInfo field = targetType.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                try
                {
                    object converted = Convert.ChangeType(value, field.FieldType);
                    field.SetValue(target, converted);
                    return true;
                }
                catch
                {
                }
            }

            return false;
        }

        private static bool TrySetMemberValueWithFallback(object target, object value, params string[] preferredNames)
        {
            if (target == null || preferredNames == null || preferredNames.Length == 0)
            {
                return false;
            }

            foreach (string name in preferredNames)
            {
                if (SetMemberValue(target, name, value))
                {
                    return true;
                }
            }

            foreach (string name in preferredNames)
            {
                if (SetMemberValueBySubstring(target, name, value))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SetMemberValueBySubstring(object target, string substring, object value)
        {
            if (target == null || string.IsNullOrEmpty(substring))
            {
                return false;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (PropertyInfo property in target.GetType().GetProperties(flags))
            {
                if (!property.CanWrite)
                {
                    continue;
                }

                if (property.Name.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        object converted = Convert.ChangeType(value, property.PropertyType);
                        property.SetValue(target, converted);
                        return true;
                    }
                    catch
                    {
                    }
                }
            }

            foreach (FieldInfo field in target.GetType().GetFields(flags))
            {
                if (field.Name.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        object converted = Convert.ChangeType(value, field.FieldType);
                        field.SetValue(target, converted);
                        return true;
                    }
                    catch
                    {
                    }
                }
            }

            return false;
        }

        private static void ForceCompleteStageState(object stageState)
        {
            if (stageState == null)
            {
                return;
            }

            try
            {
                MethodInfo finishMethod = stageState.GetType().GetMethod("ForceComplete", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                finishMethod?.Invoke(stageState, null);
            }
            catch
            {
            }
        }

        private static bool TryGetFreeSpinsState(GameState st, out object stageState, out object freeSpinsState)
        {
            stageState = null;
            freeSpinsState = null;

            if (st == null)
            {
                return false;
            }

            if (TryScanForFreeSpins(st.Stage, out stageState, out freeSpinsState))
            {
                return true;
            }

            if (TryScanForFreeSpins(st, out stageState, out freeSpinsState))
            {
                return true;
            }

            return false;
        }

        private static bool TryScanForFreeSpins(object source, out object stageState, out object freeSpinsState)
        {
            stageState = null;
            freeSpinsState = null;

            if (source == null)
            {
                return false;
            }

            if (TryExtractFreeSpins(source, out freeSpinsState))
            {
                stageState = source;
                return true;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (PropertyInfo property in source.GetType().GetProperties(flags))
            {
                if (!property.CanRead)
                {
                    continue;
                }

                object child;
                try
                {
                    child = property.GetValue(source);
                }
                catch
                {
                    continue;
                }

                if (!IsStageStateObject(child))
                {
                    continue;
                }

                if (TryExtractFreeSpins(child, out freeSpinsState))
                {
                    stageState = child;
                    return true;
                }
            }

            foreach (FieldInfo field in source.GetType().GetFields(flags))
            {
                object child;
                try
                {
                    child = field.GetValue(source);
                }
                catch
                {
                    continue;
                }

                if (!IsStageStateObject(child))
                {
                    continue;
                }

                if (TryExtractFreeSpins(child, out freeSpinsState))
                {
                    stageState = child;
                    return true;
                }
            }

            return false;
        }

        private static bool TryExtractFreeSpins(object source, out object freeSpinsState)
        {
            freeSpinsState = null;
            if (source == null)
            {
                return false;
            }

            if (TryGetMemberValue(source, "FreeSpins", out object value) && IsFreeSpinsStateObject(value))
            {
                freeSpinsState = value;
                return true;
            }

            if (TryGetMemberValueBySubstring(source, "FreeSpin", out value) && IsFreeSpinsStateObject(value))
            {
                freeSpinsState = value;
                return true;
            }

            return false;
        }

        private static bool IsStageStateObject(object value)
        {
            if (value == null)
            {
                return false;
            }

            string typeName = value.GetType().Name;
            if (string.IsNullOrEmpty(typeName))
            {
                return false;
            }

            return typeName.IndexOf("State", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   typeName.IndexOf("Config", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static bool IsFreeSpinsStateObject(object value)
        {
            if (value == null)
            {
                return false;
            }

            string typeName = value.GetType().Name;
            if (string.IsNullOrEmpty(typeName))
            {
                return false;
            }

            return typeName.IndexOf("FreeSpin", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool TryInvokeFreeSpinsForfeit(object freeSpinsState, int amount)
        {
            if (freeSpinsState == null)
            {
                return false;
            }

            try
            {
                Type type = freeSpinsState.GetType();
                MethodInfo forfeitWithAmount = type.GetMethod("Forfeit", new[] { typeof(int) });
                if (forfeitWithAmount != null)
                {
                    int value = amount < 0 ? 0 : amount;
                    forfeitWithAmount.Invoke(freeSpinsState, new object[] { value });
                    return true;
                }

                MethodInfo forfeitAll = type.GetMethod("Forfeit", Type.EmptyTypes);
                if (forfeitAll != null)
                {
                    forfeitAll.Invoke(freeSpinsState, null);
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private static bool TryGetMemberValue(object target, string memberName, out object value)
        {
            value = null;
            if (target == null || string.IsNullOrEmpty(memberName))
            {
                return false;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo property = target.GetType().GetProperty(memberName, flags);
            if (property != null)
            {
                try
                {
                    value = property.GetValue(target);
                    return true;
                }
                catch
                {
                }
            }

            FieldInfo field = target.GetType().GetField(memberName, flags);
            if (field != null)
            {
                try
                {
                    value = field.GetValue(target);
                    return true;
                }
                catch
                {
                }
            }

            return false;
        }

        private static bool TryGetMemberValueBySubstring(object target, string substring, out object value)
        {
            value = null;
            if (target == null || string.IsNullOrEmpty(substring))
            {
                return false;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (PropertyInfo property in target.GetType().GetProperties(flags))
            {
                if (property.Name.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        value = property.GetValue(target);
                        return true;
                    }
                    catch
                    {
                    }
                }
            }

            foreach (FieldInfo field in target.GetType().GetFields(flags))
            {
                if (field.Name.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        value = field.GetValue(target);
                        return true;
                    }
                    catch
                    {
                    }
                }
            }

            return false;
        }

        private static void CommitFreeSpinsState(object stageState, object freeSpinsState)
        {
            if (stageState == null || freeSpinsState == null)
            {
                return;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo property = stageState.GetType().GetProperty("FreeSpins", flags);
            if (property != null && property.CanWrite)
            {
                try
                {
                    property.SetValue(stageState, freeSpinsState);
                    return;
                }
                catch
                {
                }
            }

            FieldInfo field = stageState.GetType().GetField("<FreeSpins>k__BackingField", flags);
            if (field != null)
            {
                try
                {
                    field.SetValue(stageState, freeSpinsState);
                }
                catch
                {
                }
            }
        }

        private static void ClearFreeSpinQueues(object target)
        {
            if (target == null)
            {
                return;
            }

            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

                foreach (PropertyInfo property in target.GetType().GetProperties(flags))
                {
                    if (!property.CanRead)
                    {
                        continue;
                    }

                    if (!NameMatchesKeywords(property.Name, FreeSpinQueueKeywords))
                    {
                        continue;
                    }

                    object value = property.GetValue(target);
                    ClearCollectionValue(value);
                }

                foreach (FieldInfo field in target.GetType().GetFields(flags))
                {
                    if (!NameMatchesKeywords(field.Name, FreeSpinQueueKeywords))
                    {
                        continue;
                    }

                    object value = field.GetValue(target);
                    ClearCollectionValue(value);
                }
            }
            catch
            {
            }
        }

        private static bool NameMatchesKeywords(string name, string[] keywords)
        {
            if (string.IsNullOrEmpty(name) || keywords == null || keywords.Length == 0)
            {
                return false;
            }

            foreach (string keyword in keywords)
            {
                if (name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ClearCollectionValue(object value)
        {
            if (value == null)
            {
                return;
            }

            try
            {
                if (value is IList list)
                {
                    if (list.Count > 0)
                    {
                        list.Clear();
                    }
                    return;
                }

                if (value is IDictionary dictionary)
                {
                    if (dictionary.Count > 0)
                    {
                        dictionary.Clear();
                    }
                    return;
                }

                MethodInfo clearMethod = value.GetType().GetMethod("Clear", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, binder: null, types: Type.EmptyTypes, modifiers: null);
                clearMethod?.Invoke(value, null);
            }
            catch
            {
            }
        }

        private static bool ForfeitRemainingFreeSpins(GameState st)
        {
            try
            {
                object stage = st?.Stage;
                if (!TryGetFreeSpinsState(st, out object stageState, out object freeSpinsState))
                {
                    return false;
                }

                long remaining = GetMemberValueAsLong(freeSpinsState, FreeSpinRemainingMembers);
                long pending = GetMemberValueAsLong(freeSpinsState, FreeSpinPendingMembers);
                long totalToForfeit = remaining + pending;

                if (totalToForfeit <= 0)
                {
                    CommitFreeSpinsState(stageState, freeSpinsState);
                    ClearFreeSpinQueues(freeSpinsState);
                    ClearFreeSpinQueues(stageState);
                    ClearFreeSpinQueues(stage);
                    ForceCompleteStageState(stageState);
                    return true;
                }

                if (TryInvokeFreeSpinsForfeit(freeSpinsState, (int)totalToForfeit))
                {
                    CommitFreeSpinsState(stageState, freeSpinsState);
                    ClearFreeSpinQueues(freeSpinsState);
                    ClearFreeSpinQueues(stageState);
                    ClearFreeSpinQueues(stage);
                    ForceCompleteStageState(stageState);
                    return true;
                }

                int stageIndex = GetCurrentStageIndex(st);
                if (stageIndex >= 0)
                {
                    st.AddFreeSpins(-(int)totalToForfeit, stageIndex);
                }

                TrySetMemberValueWithFallback(freeSpinsState, 0, FreeSpinRemainingMembers);
                TrySetMemberValueWithFallback(freeSpinsState, 0, FreeSpinPendingMembers);
                IncrementMemberValueWithFallback(freeSpinsState, totalToForfeit, FreeSpinForfeitMembers);
                IncrementMemberValueWithFallback(freeSpinsState, totalToForfeit, FreeSpinTotalForfeitMembers);

                TrySetMemberValueWithFallback(stageState, 0, FreeSpinRemainingMembers);
                TrySetMemberValueWithFallback(stageState, 0, FreeSpinPendingMembers);
                IncrementMemberValueWithFallback(stageState, totalToForfeit, FreeSpinForfeitMembers);
                IncrementMemberValueWithFallback(stageState, totalToForfeit, FreeSpinTotalForfeitMembers);

                CommitFreeSpinsState(stageState, freeSpinsState);
                ClearFreeSpinQueues(freeSpinsState);
                ClearFreeSpinQueues(stageState);
                ClearFreeSpinQueues(stage);
                ForceCompleteStageState(stageState);
                return true;
            }
            catch
            {
            }

            return false;
        }

        private static int GetCurrentStageIndex(GameState st)
        {
            try
            {
                return st?.Stage?.Index ?? -1;
            }
            catch
            {
                return -1;
            }
        }

        private static long GetMemberValueAsLong(object target, params string[] preferredNames)
        {
            if (target == null)
            {
                return 0;
            }

            if (preferredNames != null && preferredNames.Length > 0)
            {
                foreach (string name in preferredNames)
                {
                    if (TryGetMemberValue(target, name, out object value))
                    {
                        return Convert.ToInt64(value);
                    }
                }

                foreach (string name in preferredNames)
                {
                    if (TryGetMemberValueBySubstring(target, name, out object value))
                    {
                        return Convert.ToInt64(value);
                    }
                }
            }

            return 0;
        }

        private static void IncrementMemberValueWithFallback(object target, long delta, params string[] preferredNames)
        {
            if (target == null || delta == 0 || preferredNames == null || preferredNames.Length == 0)
            {
                return;
            }

            foreach (string name in preferredNames)
            {
                if (TryGetMemberValue(target, name, out object value) && SetMemberValue(target, name, Convert.ToInt64(value) + delta))
                {
                    return;
                }
            }

            foreach (string name in preferredNames)
            {
                if (TryGetMemberValueBySubstring(target, name, out object value) && SetMemberValueBySubstring(target, name, Convert.ToInt64(value) + delta))
                {
                    return;
                }
            }
        }

        private static long GetEventPayoutForMaxWin(GameState st, bool preferFinancialIfGreater)
        {
            long payoutsSum = 0;
            try
            {
                var payouts = st?.GetPayouts();
                if (payouts != null && payouts.Count > 0)
                {
                    payoutsSum = payouts.Sum(p => p.Amount);
                    if (!preferFinancialIfGreater && payoutsSum > 0)
                    {
                        return payoutsSum;
                    }
                }
            }
            catch
            {
            }

            long financialEventPayout = st?.Financials?.EventPayout ?? 0;
            if (preferFinancialIfGreater)
            {
                return Math.Max(payoutsSum, financialEventPayout);
            }

            if (financialEventPayout > 0)
            {
                return financialEventPayout;
            }

            return payoutsSum;
        }

        private static void ReducePayoutsBy(GameState st, long reduceAmount)
        {
            if (reduceAmount <= 0)
            {
                return;
            }

            var payouts = st?.GetPayouts();
            if (payouts == null || payouts.Count == 0)
            {
                return;
            }

            long remainingReduction = reduceAmount;
            for (int i = payouts.Count - 1; i >= 0 && remainingReduction > 0; i--)
            {
                var payout = payouts[i];
                if (payout == null)
                {
                    continue;
                }

                long amount = payout.Amount;
                if (amount <= 0)
                {
                    continue;
                }

                long reduction = Math.Min(amount, remainingReduction);
                SetMemberValue(payout, "Amount", amount - reduction);
                remainingReduction -= reduction;
            }
        }

        private static void AdjustFinancialsForOverflow(GameState st, long overflow)
        {
            if (overflow <= 0)
            {
                return;
            }

            try
            {
                var financials = st?.Financials;
                if (financials == null)
                {
                    return;
                }

                DecrementFinancialValue(financials, "EventPayout", overflow);
                DecrementFinancialValue(financials, "EventWin", overflow);
                DecrementFinancialValue(financials, "TotalWin", overflow);
            }
            catch
            {
            }
        }

        private static void DecrementFinancialValue(object financials, string memberName, long amount)
        {
            if (financials == null || string.IsNullOrEmpty(memberName) || amount <= 0)
            {
                return;
            }

            try
            {
                PropertyInfo property = financials.GetType().GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null && property.CanRead && property.CanWrite)
                {
                    long current = Convert.ToInt64(property.GetValue(financials));
                    property.SetValue(financials, Math.Max(0, current - amount));
                    return;
                }

                FieldInfo field = financials.GetType().GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    long current = Convert.ToInt64(field.GetValue(financials));
                    field.SetValue(financials, Math.Max(0, current - amount));
                }
            }
            catch
            {
            }
        }




        private void UpdateScatterSymbols(GameState st)
        {
            StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
            if (stageConfig.ScatterSymbolProgression == null || stageConfig.ScatterSymbolProgression.Count == 0)
            {
                return;
            }
            List<DisplayItem> list = (
                from x in st.Display.MatchSymbol(stageConfig.ScatterSymbolToReplace)
                orderby x.Column
                select x).ToList<DisplayItem>();
            if (list.Count == 0)
            {
                return;
            }
            Scratch eventScratch = (Scratch)st.EventScratch;
            foreach (DisplayItem displayItem in list)
            {
                int num = Math.Min(eventScratch.NumScatterSymbolsReplaced, stageConfig.ScatterSymbolProgression.Count - 1);
                displayItem.SetBaseSymbol(stageConfig.ScatterSymbolProgression[num]);
                Scratch numScatterSymbolsReplaced = eventScratch;
                numScatterSymbolsReplaced.NumScatterSymbolsReplaced = numScatterSymbolsReplaced.NumScatterSymbolsReplaced + 1;
            }
        }

        private static IReadOnlyList<string> ExtractEffectData(object[] parameters)
        {
            if (parameters != null && parameters.Length > 0 && parameters[0] is IReadOnlyList<string> list)
            {
                return list;
            }
            return Array.Empty<string>();
        }

        private static Dictionary<string, string> ParseEffectData(IReadOnlyList<string> data)
        {
            Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < data.Count; i++)
            {
                string entry = data[i];
                if (string.IsNullOrWhiteSpace(entry))
                {
                    continue;
                }
                int separator = entry.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }
                string key = entry.Substring(0, separator).Trim();
                string value = entry.Substring(separator + 1).Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    dictionary[key] = value;
                }
            }
            return dictionary;
        }

        private static List<string> ParseStageList(Dictionary<string, string> dataMap)
        {
            if (dataMap != null && dataMap.TryGetValue("Stages", out string rawStages) && !string.IsNullOrWhiteSpace(rawStages))
            {
                return rawStages.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select((string s) => s.Trim()).Where((string s) => !string.IsNullOrWhiteSpace(s)).ToList();
            }
            return new List<string> { "FreeSpins" };
        }

        private static List<uint> ParseWeightList(Dictionary<string, string> dataMap, int expectedCount)
        {
            List<uint> weights = new List<uint>(expectedCount);
            if (dataMap != null && dataMap.TryGetValue("Weights", out string rawWeights) && !string.IsNullOrWhiteSpace(rawWeights))
            {
                string[] parts = rawWeights.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < expectedCount; i++)
                {
                    if (i < parts.Length && uint.TryParse(parts[i].Trim(), out uint weightValue))
                    {
                        weights.Add(weightValue);
                    }
                    else
                    {
                        weights.Add(1u);
                    }
                }
            }
            else
            {
                for (int j = 0; j < expectedCount; j++)
                {
                    weights.Add(1u);
                }
            }
            ulong total = 0L;
            for (int k = 0; k < weights.Count; k++)
            {
                total += weights[k];
            }
            if (total == 0L)
            {
                for (int l = 0; l < weights.Count; l++)
                {
                    weights[l] = 1u;
                }
            }
            return weights;
        }

        private FreeSpinsConfig ResolveFreeSpinsConfig(string targetStageName)
        {
            GameStageConfig stage = base.Config.GameStages.Get(targetStageName);
            if (stage == null)
            {
                throw new Exception(string.Concat("Unknown target stage for free spins: ", targetStageName));
            }
            return this.StageConfigModule.GetFreeSpinsConfig(stage.Index);
        }

        private void ExecuteStandardFreeSpins(GameState st)
        {
            FreeSpinsConfig config = this.ResolveFreeSpinsConfig("FreeSpins");
            int spins = Math.Max(1, config.TriggerSpins);
            if (TryGetTestDataInt(st.TestData, "StandardFreeSpins", "spins", out int sectionSpins) || TryGetTestDataInt(st.TestData, "spins", out sectionSpins))
            {
                spins = Math.Max(1, sectionSpins);
            }

            // If choice is enabled, mirror natural trigger flow: queue the target stage
            // and launch the FreeSpinsChoice bonus so the client sees the picker before FS.
            if (config.EnableChoice)
            {
                st.Tokens.Set(Token.PendingFreeSpinsStage, config.StageIndex);
                st.InGameProgress.Set("PendingFreeSpinsStageIndex", config.StageIndex.ToString());
                st.AwardBonusGame("FreeSpinsChoice");
                return;
            }

            st.Tokens.Set(Token.PendingFreeSpinsStage, 0L);
            st.AddFreeSpins(spins, config.StageIndex);
        }

        // Super and Max free-spin variants have been removed; all awards use ExecuteStandardFreeSpins.

        private void ExecuteMysteryFreeSpins(GameState st, IReadOnlyList<string> rawData)
        {
            Dictionary<string, string> dataMap = ParseEffectData(rawData);
            List<string> stageNames = ParseStageList(dataMap);
            if (TryGetTestDataString(st.TestData, "Mystery", "stages", out string stageOverride) || TryGetTestDataString(st.TestData, "stages", out stageOverride))
            {
                List<string> overrideStages = stageOverride.Split(new char[] { ',', '|', ';' }, StringSplitOptions.RemoveEmptyEntries).Select((string s) => s.Trim()).Where((string s) => !string.IsNullOrWhiteSpace(s)).ToList();
                List<string> validated = new List<string>();
                for (int i = 0; i < overrideStages.Count; i++)
                {
                    string normalized = this.NormalizeStageName(overrideStages[i]);
                    if (!string.IsNullOrEmpty(normalized))
                    {
                        validated.Add(normalized);
                    }
                }
                if (validated.Count > 0)
                {
                    stageNames = validated;
                }
            }
            string forcedStageName = null;
            if (TryGetTestDataString(st.TestData, "Mystery", "stage", out string specificStage) || TryGetTestDataString(st.TestData, "stage", out specificStage))
            {
                forcedStageName = specificStage;
            }
            int? forcedIndex = null;
            if (TryGetTestDataInt(st.TestData, "Mystery", "index", out int stageIndex) || TryGetTestDataInt(st.TestData, "index", out stageIndex))
            {
                forcedIndex = stageIndex;
            }
            string weightOverrideString = null;
            List<uint> weights = null;
            if (TryGetTestDataString(st.TestData, "Mystery", "weights", out string overrideWeights) || TryGetTestDataString(st.TestData, "weights", out overrideWeights))
            {
                weightOverrideString = overrideWeights;
                weights = ParseWeightOverrideString(weightOverrideString, stageNames.Count);
            }
            if (stageNames.Count == 0)
            {
                // Default mystery selection now only targets the standard FreeSpins stage.
                stageNames.Add("FreeSpins");
                if (!string.IsNullOrWhiteSpace(weightOverrideString))
                {
                    weights = ParseWeightOverrideString(weightOverrideString, stageNames.Count);
                }
            }
            if (weights == null || weights.Count != stageNames.Count)
            {
                weights = ParseWeightList(dataMap, stageNames.Count);
            }
            List<int> indices = new List<int>(stageNames.Count);
            for (int i = 0; i < stageNames.Count; i++)
            {
                indices.Add(i);
            }
            string resolvedStage = null;
            if (!string.IsNullOrWhiteSpace(forcedStageName))
            {
                resolvedStage = this.NormalizeStageName(forcedStageName);
                if (resolvedStage == null)
                {
                    int idx = FindStageIndex(stageNames, forcedStageName);
                    if (idx >= 0 && idx < stageNames.Count)
                    {
                        resolvedStage = this.NormalizeStageName(stageNames[idx]);
                    }
                }
            }
            int selectedIndex = 0;
            if (resolvedStage == null)
            {
                if (forcedIndex.HasValue)
                {
                    selectedIndex = Math.Max(0, Math.Min(forcedIndex.Value, stageNames.Count - 1));
                }
                else
                {
                    WeightedSet<int> selector = new WeightedSet<int>(indices, weights);
                    selectedIndex = selector.GetItem(base.Rng, "purchase-mystery-selection");
                }
                resolvedStage = this.NormalizeStageName(stageNames[Math.Max(0, Math.Min(selectedIndex, stageNames.Count - 1))]);
            }
            if (resolvedStage == null)
            {
                resolvedStage = this.NormalizeStageName("FreeSpins") ?? "FreeSpins";
            }
            this.RouteMysterySelection(st, resolvedStage);
        }

        private void RouteMysterySelection(GameState st, string stageName)
        {
            // Mystery selection now always routes to the standard FreeSpins flow.
            this.ExecuteStandardFreeSpins(st);
        }

        private string NormalizeStageName(string stageName)
        {
            if (string.IsNullOrWhiteSpace(stageName))
            {
                return null;
            }
            try
            {
                return base.Config.GameStages.Get(stageName).Name;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Gets display name from test data. Uses same keying as ModifyDisplaySeed: Display/name or (displayName, "seed") so test data has priority regardless of ante mode.</summary>
        private static bool TryGetDisplayNameFromTestData(GameState st, out string displayName)
        {
            displayName = null;
            if (st?.TestData == null)
                return false;

            // Use ITestDataSection directly (same as Max_waysModule.ModifyDisplaySeed and engine TryGetTestDataDisplay) so test data is read reliably.
            var td = st.TestData as ITestDataSection;
            if (td == null || !td.IsValid)
                return false;

            // 1) Engine pattern: Display section with name attribute (e.g. <Display name="ReelSet1" /> in new.testdata)
            if (td.TryGetValue("Display", "name", out string nameVal) && !string.IsNullOrWhiteSpace(nameVal))
            {
                displayName = nameVal.Trim();
                return true;
            }
            if (td.TryGetSection("Display", out var disp) && disp != null && disp.TryGetValue("name", out string nameVal2) && !string.IsNullOrWhiteSpace(nameVal2))
            {
                displayName = nameVal2.Trim();
                return true;
            }
            // 2) Same keying as ModifyDisplaySeed: test data has (displayName, "seed") e.g. <ReelSet1 seed="..." />
            for (int i = 1; i <= 9; i++)
            {
                string reelName = "ReelSet" + i;
                if (td.TryGetValue(reelName, "seed", out string _))
                {
                    displayName = reelName;
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetTestDataInt(object testDataObj, string attribute, out int value)
        {
            value = 0;
            if (TryGetTestDataString(testDataObj, attribute, out string raw) && int.TryParse(raw, out int parsed))
            {
                value = parsed;
                return true;
            }
            return false;
        }

        private static bool TryGetTestDataInt(object testDataObj, string section, string attribute, out int value)
        {
            value = 0;
            if (TryGetTestDataString(testDataObj, section, attribute, out string raw) && int.TryParse(raw, out int parsed))
            {
                value = parsed;
                return true;
            }
            return false;
        }

        private static bool TryGetTestDataString(object testDataObj, string attribute, out string value)
        {
            value = null;
            if (testDataObj == null || string.IsNullOrWhiteSpace(attribute))
            {
                return false;
            }

            try
            {
                // Check IsValid property if it exists using reflection
                System.Type type = testDataObj.GetType();
                System.Reflection.PropertyInfo isValidProp = type.GetProperty("IsValid");
                if (isValidProp != null && isValidProp.PropertyType == typeof(bool))
                {
                    bool isValid = (bool)isValidProp.GetValue(testDataObj);
                    if (!isValid)
                    {
                        return false;
                    }
                }

                // Try TryGetValue with 2 parameters using reflection
                object resultObj = null;
                var methodResult = CallMethodWithOutParam(testDataObj, "TryGetValue", attribute);
                if (methodResult != null && methodResult.Item1)
                {
                    resultObj = methodResult.Item2;
                }

                if (resultObj is string result && !string.IsNullOrEmpty(result))
                {
                    value = result.Trim();
                    return value.Length > 0;
                }
            }
            catch
            {
                // Reflection access failed
            }

            return false;
        }

        private static bool TryGetTestDataString(object testDataObj, string section, string attribute, out string value)
        {
            value = null;
            if (testDataObj == null || string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(attribute))
            {
                return false;
            }

            try
            {
                // Check IsValid property if it exists using reflection
                System.Type type = testDataObj.GetType();
                System.Reflection.PropertyInfo isValidProp = type.GetProperty("IsValid");
                if (isValidProp != null && isValidProp.PropertyType == typeof(bool))
                {
                    bool isValid = (bool)isValidProp.GetValue(testDataObj);
                    if (!isValid)
                    {
                        return false;
                    }
                }

                // Try TryGetValue with 3 parameters using reflection
                object resultObj = null;
                var methodResult = CallMethodWithOutParam(testDataObj, "TryGetValue", section, attribute);
                if (methodResult != null && methodResult.Item1)
                {
                    resultObj = methodResult.Item2;
                }

                if (resultObj is string result && !string.IsNullOrEmpty(result))
                {
                    value = result.Trim();
                    return value.Length > 0;
                }

                // Fallback: Try TryGetSection then TryGetValue
                var sectionResult = CallMethodWithOutParam(testDataObj, "TryGetSection", section);
                if (sectionResult != null && sectionResult.Item1 && sectionResult.Item2 != null)
                {
                    return TryGetTestDataString(sectionResult.Item2, attribute, out value);
                }
            }
            catch
            {
                // Reflection access failed
            }

            return false;
        }

        // Helper to call methods with out parameters using reflection (only for test data, not for main logic)
        private static System.Tuple<bool, object> CallMethodWithOutParam(object obj, string methodName, params object[] args)
        {
            try
            {
                // Use reflection to call methods with out parameters
                System.Type type = obj.GetType();
                System.Reflection.MethodInfo method = type.GetMethod(methodName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                if (method != null)
                {
                    // Create array with null for out parameter
                    object[] methodArgs = new object[args.Length + 1];
                    Array.Copy(args, methodArgs, args.Length);
                    methodArgs[args.Length] = null; // out parameter placeholder
                    
                    bool success = (bool)method.Invoke(obj, methodArgs);
                    object outValue = methodArgs[args.Length];
                    return System.Tuple.Create(success, outValue);
                }
            }
            catch
            {
                // Reflection failed
            }
            return null;
        }

        private static int FindStageIndex(IReadOnlyList<string> stageNames, string stageName)
        {
            if (stageNames == null || stageNames.Count == 0 || string.IsNullOrWhiteSpace(stageName))
            {
                return -1;
            }
            for (int i = 0; i < stageNames.Count; i++)
            {
                if (string.Equals(stageNames[i], stageName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static List<uint> ParseWeightOverrideString(string rawWeights, int expectedCount)
        {
            if (string.IsNullOrWhiteSpace(rawWeights) || expectedCount <= 0)
            {
                return null;
            }
            string[] parts = rawWeights.Split(new char[] { ',', '|', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return null;
            }
            List<uint> weights = new List<uint>(expectedCount);
            for (int i = 0; i < expectedCount; i++)
            {
                if (i < parts.Length && uint.TryParse(parts[i].Trim(), out uint parsed))
                {
                    weights.Add(parsed);
                }
                else
                {
                    weights.Add(1u);
                }
            }
            ulong total = 0L;
            for (int j = 0; j < weights.Count; j++)
            {
                total += weights[j];
            }
            if (total == 0L)
            {
                for (int k = 0; k < weights.Count; k++)
                {
                    weights[k] = 1u;
                }
            }
            return weights;
        }
        private void EnforceCascadeSafeZone(GameState st)
        {
            try
            {
                // Only apply during Buy Feature (active)
                long buyWait = st.Tokens.Get(Token.BuyFeatureActive);
                if (buyWait != 1L)
                {
                    // System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] Skipped: BuyFeature={buyWait}");
                    return;
                }

                // Get Stage Config to identify Scatter symbol
                StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
                if (stageConfig == null) { System.Diagnostics.Debug.WriteLine("[CascadeSafeZone] Skipped: StageConfig is null"); return; }
                
                SymbolConfig scatterSymbol = null;
                
                // Try to get Scatter from FreeSpinsConfigs first (standard Anvil pattern)
                if (stageConfig.FreeSpinsConfigs != null && stageConfig.FreeSpinsConfigs.Count > 0)
                {
                    FreeSpinsConfig freeSpinsConfig = stageConfig.FreeSpinsConfigs[0];
                    scatterSymbol = freeSpinsConfig.TriggerSymbol;
                }
                
                // Fallback: If not found in config, look for standard "Scatter" symbol by name
                if (scatterSymbol == null && base.Config?.Symbols != null)
                {
                    System.Diagnostics.Debug.WriteLine("[CascadeSafeZone] FreeSpinsConfigs missing or empty. Fallback: Looking for 'Scatter' by name.");
                    try
                    {
                        scatterSymbol = base.Config.Symbols.Get("Scatter");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] Fallback lookup failed: {ex.Message}");
                    }
                }
                
                if (scatterSymbol == null)
                {
                     System.Diagnostics.Debug.WriteLine("[CascadeSafeZone] Skipped: Could not identify Scatter symbol (Config missing & Name lookup failed)");
                     return;
                }
                
                System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] Target Scatter: {scatterSymbol.Name} (ID {scatterSymbol.Id})");

                SymbolConfig safeSymbol = null;
                // Use base.Config.Symbols to access global symbol configuration
                if (base.Config?.Symbols != null)
                {
                    try 
                    {
                         safeSymbol = base.Config.Symbols.Get("Low1");
                    }
                    catch {}
                    
                    if (safeSymbol == null)
                    {
                        try 
                        {
                            safeSymbol = base.Config.Symbols.Get("Low2");
                        }
                        catch {}
                    }
                }
                
                if (safeSymbol == null)
                {
                    System.Diagnostics.Debug.WriteLine("[CascadeSafeZone] Skipped: Could not find safe symbol (Low1/Low2)");
                    return;
                }
                
                System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] Safe Symbol: {safeSymbol.Name} (ID {safeSymbol.Id})");

                // Find all Scatters in the current display
                List<DisplayItem> scatters = st.Display.MatchSymbol(scatterSymbol);
                
                if (scatters != null && scatters.Count > 0)
                {
                    System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] PASS 1: Found {scatters.Count} scatters to replace.");
                    foreach (DisplayItem item in scatters)
                    {
                        item.SetBaseSymbol(safeSymbol);
                    }
                    
                    // Verify replacement
                    var remaining = st.Display.MatchSymbol(scatterSymbol);
                    System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] PASS 1: Verification - Remaining Scatters: {remaining.Count}");
                }
                else
                {
                     System.Diagnostics.Debug.WriteLine("[CascadeSafeZone] No scatters found in display via MatchSymbol.");
                     // DEBUG: Dump display to see what's there
                     // System.Diagnostics.Debug.WriteLine($"[CascadeSafeZone] Display Dump: {st.Display.ToString()}");
                }
            }
            catch (Exception ex)
            {
                 System.Diagnostics.Debug.WriteLine($"[EnforceCascadeSafeZone] Error: {ex.Message} \n {ex.StackTrace}");
            }
        }
    }
}