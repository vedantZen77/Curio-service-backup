using Anvil.Core.Engine;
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

        //private Anvil.GameLogic.WildMultiplierModule WildMultiplierModule;

        private Anvil.GameLogic.JackpotModule JackpotModule;
        private string _currentStageName;
        private bool _isMaxWinStageActive;

        private static readonly string[] FreeSpinRemainingMembers = { "Remaining", "remaining", "RemainingSpins", "SpinsRemaining" };
        private static readonly string[] FreeSpinPendingMembers = { "Pending", "pending", "PendingSpins" };
        private static readonly string[] FreeSpinForfeitMembers = { "Forfeit", "forfeit", "Forfeited" };
        private static readonly string[] FreeSpinTotalForfeitMembers = { "TotalForfeit", "totalForfeit", "TotalForfeited" };
        private static readonly string[] FreeSpinQueueKeywords = { "Queue", "queue", "Spins", "spins", "Entries", "entries", "Award", "awards", "List" };
        private static readonly BindingFlags DisplayItemBindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly PropertyInfo DisplayItemSymbolProperty = typeof(DisplayItem).GetProperty("Symbol", DisplayItemBindingFlags);
        private static readonly PropertyInfo DisplayItemBaseSymbolProperty = typeof(DisplayItem).GetProperty("BaseSymbol", DisplayItemBindingFlags);
        private static readonly FieldInfo DisplayItemSymbolField = typeof(DisplayItem).GetFields(DisplayItemBindingFlags).FirstOrDefault(f => typeof(SymbolConfig).IsAssignableFrom(f.FieldType) && f.Name.IndexOf("symbol", StringComparison.OrdinalIgnoreCase) >= 0 && f.Name.IndexOf("base", StringComparison.OrdinalIgnoreCase) < 0);
        private static readonly FieldInfo DisplayItemBaseSymbolField = typeof(DisplayItem).GetFields(DisplayItemBindingFlags).FirstOrDefault(f => typeof(SymbolConfig).IsAssignableFrom(f.FieldType) && f.Name.IndexOf("base", StringComparison.OrdinalIgnoreCase) >= 0);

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
            //this.WildMultiplierModule = this._config.CreateWildMultiplierModule();
            this.JackpotModule = this._config.CreateJackpotModule();
        }

        public override object CreateEventScratchState()
        {
            return new Scratch();
        }

        public override IDisplayGenerator DetermineDisplayGenerator(IGameEventData evt, GameState st, DisplayGeneratorConfig config)
        {
            // Use ReelSet10 or ReelSet11 when buy feature is active (token set in OnPurchase, cleared after buy spin in OnSpinPrePayout)
            // Retrieve the stored selection from InGameProgress to ensure consistency across cascades
            if (st != null && st.Tokens.Get(Token.BuyFeatureActive) == 1L)
            {
                string buyFeatureDisplayName = "ReelSet10"; // Default fallback
                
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
                    return base.DetermineDisplayGenerator(evt, st, selectedConfig);
                }
                throw new Exception($"Buy feature is active but display '{buyFeatureDisplayName}' was not found in configuration.");
            }

            bool isSpinOrFreeSpin = evt.EventType == GameEventType.Spin || evt.EventType == GameEventType.FreeSpin;
            if (isSpinOrFreeSpin && st != null)
            {

                    StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);

                
            }

            // Fall back to default behavior (weighted selection or default display)
            // This handles: ante bet disabled, no manual display configured, or other event types
            if (config != null)
            {
                return base.DetermineDisplayGenerator(evt, st, config);
            }
            return base.DetermineDisplayGenerator(evt, st, config);
        }


        public override void ModifyDisplaySeed(IGameEventData evt, GameState st, DisplayGeneratorConfig config, int[][] seed)
        {
            this.Max_waysModule.ModifyDisplaySeed(st, base.Rng, config, seed);
        }

        public override void OnPurchase(IGameEventData evt, GameState st)
        {
            // Store which purchase option was selected
            if (st?.Purchase != null)
            {
                st.Tokens.Set(Token.BuyFeatureActive, 1L);
                st.Tokens.Set(Token.BuyFeatureOptionId, (long)st.Purchase.Id);
                
                // Randomly select ReelSet10 or ReelSet11 for this purchase session
                // 50/50 probability
                // Use WeightedSet to select 0 or 1 deterministically with st.Rng (IRandom)
                WeightedSet<int> coinFlip = new WeightedSet<int>(new[] { 0, 1 }, new[] { 1u, 1u });
                int selection = coinFlip.GetItem(base.Rng, "BuyFeatureReelSetSelection");
                string selectedReelSet = (selection == 0) ? "ReelSet10" : "ReelSet11";
                
                // Store in InGameProgress so it persists for re-spins/cascades/triggers within this session
                if (st.InGameProgress != null)
                {
                    st.InGameProgress.Set("BuyFeatureReelSet", selectedReelSet);
                    // System.Diagnostics.Debug.WriteLine($"[BuyFeature] Selected Display: {selectedReelSet}");

                    // When the 2nd purchase option (index 1) is selected, enable double multiplier
                    // for every win during the free spins session
                    st.InGameProgress.Set("BuyFeatureDoubleMultiplier", st.Purchase.Id == 1 ? "1" : "0");

                    // Force a 4+ scatter visual on the buy spin before transitioning into FreeSpins.
                    // This is intentionally visual-only; buy options are configured to remove win results.
                    if (st.Purchase.Id == 0 || st.Purchase.Id == 1)
                    {
                        st.InGameProgress.Set("BuyFeatureForceScatters", "1");
                    }
                }

                // Award the purchased free spins explicitly so the forced scatter visuals don't double-trigger free spins.
                // Keep the exact spin counts (12 / 18) to preserve buy economics.
                if (st.Purchase.Id == 0 || st.Purchase.Id == 1)
                {
                    int spins = st.Purchase.Id == 0 ? 12 : 18;
                    GameStageConfig freeSpinsStage = base.Config.GameStages.Get("FreeSpins");
                    st.AddFreeSpins(spins, freeSpinsStage.Index);
                }
            }
        }

        public override void ExecuteMethod(IGameEventData evt, GameState st, string method, params object[] parameters)
        {
            IReadOnlyList<string> data = ExtractEffectData(parameters);
            switch (method)
            {
                case "AwardStandardFreeSpins":
                case "AwardEnhancedFreeSpins":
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
            this.EnforceBuyFeatureScatterVisuals(st);
            this.UpdateScatterSymbols(st);
        }

        public override void OnCollapseDisplayGenerated(IGameEventData evt, GameState st)
        {
            this.EnforceCascadeSafeZone(st);
            this.EnforceBuyFeatureScatterVisuals(st);
            this.UpdateScatterSymbols(st);
        }

        public override void OnEventStart(IGameEventData evt, GameState st)
        {
            this.HandleStageTransition(st);

            this.Max_waysModule.ClearTransientTokenValues(st);
            //this.WildMultiplierModule.Reset(st);
            this.JackpotModule.ClearTransientTokenValues(evt, st);

            if (evt.EventType == GameEventType.FreeSpin)
            {

            }

            if (evt.EventType == GameEventType.Spin && st.Stage.Name == "BaseGame")
            {

                // Clear BuyFeatureDoubleMultiplier on BaseGame spin to prevent leaking into normal gameplay
                if (st.InGameProgress != null)
                {
                    st.InGameProgress.Set("BuyFeatureDoubleMultiplier", "0");
                }
            }
        }

        public override void OnSpinPrePayout(IGameEventData evt, GameState st)
        {
            StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
            
            // Check if this is a buy feature spin
            bool isBuySpin = st.Tokens.Get(Token.BuyFeatureActive) > 0;
            if (isBuySpin)
            {
                // Clear the buy feature flag and option ID
                st.Tokens.Set(Token.BuyFeatureActive, 0L);
                st.Tokens.Set(Token.BuyFeatureOptionId, 0L);

                // Clear visual enforcement marker at the end of the buy spin.
                if (st?.InGameProgress != null)
                {
                    try { st.InGameProgress.Set("BuyFeatureForceScatters", "0"); } catch { }
                }
            }

            // Buy feature spins already pre-award free spins and should not run any normal triggers.
            if (isBuySpin)
            {
                return;
            }
            
            // Normal free spin trigger logic
            // Evaluate multi-tier free spins using the stage's configured rules
            if (!this.FreeSpinModule.TryTrigger(evt, st, stageConfig, base.Rng))
            {
                // Fallback to legacy single-config trigger if needed
                this.FreeSpinModule.TryTrigger(evt, st, stageConfig.FreeSpinsConfig);
            }

            this.JackpotModule.TryTrigger(st, base.Rng, base.BetSettings);
        }

        private void EnforceBuyFeatureScatterVisuals(GameState st)
        {
            if (st?.InGameProgress == null || st?.Stage == null)
            {
                return;
            }
            if (!string.Equals(st.Stage.Name, "BaseGame", StringComparison.Ordinal))
            {
                return;
            }

            string marker;
            try
            {
                marker = st.InGameProgress.Get("BuyFeatureForceScatters");
            }
            catch
            {
                return;
            }
            if (!string.Equals(marker, "1", StringComparison.Ordinal))
            {
                return;
            }

            string displayName = null;
            try
            {
                displayName = st.InGameProgress.Get("BuyFeatureReelSet");
            }
            catch { }

            // Only apply to the dedicated buy reelsets.
            if (!string.Equals(displayName, "ReelSet10", StringComparison.Ordinal) &&
                !string.Equals(displayName, "ReelSet11", StringComparison.Ordinal))
            {
                return;
            }

            SymbolConfig scatterSymbol = null;
            try
            {
                scatterSymbol = base.Config.Symbols.Get("Scatter");
            }
            catch
            {
                scatterSymbol = null;
            }
            if (scatterSymbol == null)
            {
                return;
            }

            List<DisplayItem> currentScatters = st.Display.MatchSymbol(scatterSymbol);
            int currentCount = currentScatters?.Count ?? 0;

            // Exact target: option 0 => 4 scatters, option 1 => 5 scatters.
            int optionId = (int)st.Tokens.Get(Token.BuyFeatureOptionId);
            int target = optionId == 1 ? 5 : 4;

            // If we have too many scatters, remove extras deterministically.
            if (currentCount > target)
            {
                SymbolConfig safeSymbol = null;
                try { safeSymbol = base.Config.Symbols.Get("Low1"); } catch { safeSymbol = null; }
                if (safeSymbol == null)
                {
                    try { safeSymbol = base.Config.Symbols.Get("Low2"); } catch { safeSymbol = null; }
                }
                if (safeSymbol != null && currentScatters != null)
                {
                    int toRemove = currentCount - target;
                    var scattersList = new List<DisplayItem>(currentScatters);
                    for (int r = 0; r < toRemove && scattersList.Count > 0; r++)
                    {
                        List<int> indexes = new List<int>(scattersList.Count);
                        List<uint> weights = new List<uint>(scattersList.Count);
                        for (int i = 0; i < scattersList.Count; i++)
                        {
                            indexes.Add(i);
                            weights.Add(1u);
                        }
                        WeightedSet<int> selector = new WeightedSet<int>(indexes, weights);
                        int chosenIndex = selector.GetItem(base.Rng, "BuyFeatureRemoveScatterIndex");
                        if (chosenIndex >= 0 && chosenIndex < scattersList.Count)
                        {
                            DisplayItem chosen = scattersList[chosenIndex];
                            scattersList.RemoveAt(chosenIndex);
                            chosen.SetBaseSymbol(safeSymbol);
                        }
                    }
                }

                // Recompute after removal
                currentScatters = st.Display.MatchSymbol(scatterSymbol);
                currentCount = currentScatters?.Count ?? 0;
            }

            int needed = target - currentCount;
            if (needed <= 0)
            {
                return;
            }

            List<DisplayItem> candidates = new List<DisplayItem>();
            HashSet<DisplayItem> scatterSet = currentScatters != null ? new HashSet<DisplayItem>(currentScatters) : new HashSet<DisplayItem>();
            foreach (DisplayItem item in st.Display)
            {
                if (item == null)
                {
                    continue;
                }
                if (scatterSet.Contains(item))
                {
                    continue;
                }
                // Row 7 is the horizontal bonus reel — scatters must only appear on the main grid (rows 0–6).
                if (item.Row >= 7)
                {
                    continue;
                }
                // Exclude placeholder cells (serialized as -1) so forced scatters only replace
                // real symbols that came from the generated seed slice for that column.
                if (!HasRenderableSymbol(item))
                {
                    continue;
                }
                candidates.Add(item);
            }
            if (candidates.Count == 0)
            {
                return;
            }

            for (int n = 0; n < needed && candidates.Count > 0; n++)
            {
                List<int> indexes = new List<int>(candidates.Count);
                List<uint> weights = new List<uint>(candidates.Count);
                for (int w = 0; w < candidates.Count; w++)
                {
                    indexes.Add(w);
                    weights.Add(1u);
                }
                WeightedSet<int> selector = new WeightedSet<int>(indexes, weights);
                int chosenIndex = selector.GetItem(base.Rng, "BuyFeatureForceScatterIndex");
                if (chosenIndex >= 0 && chosenIndex < candidates.Count)
                {
                    DisplayItem chosen = candidates[chosenIndex];
                    candidates.RemoveAt(chosenIndex);
                    chosen.SetBaseSymbol(scatterSymbol);
                }
            }
        }

        public override void OnSpinRoundComplete(IGameEventData evt, GameState st)
        {
            if (evt.EventType == GameEventType.FreeSpin)
            {
                StageConfig stageConfig = this.StageConfigModule.GetStageConfig(st);
                this.FreeSpinModule.UpdateMultiplier(st, stageConfig, st.GetPayouts());
                this.ApplyFreeSpinMaxWin(st);
                this.JackpotModule.TrackWildCountForCurrentRound(st);
            }
            else if (evt.EventType == GameEventType.Spin && st.Stage.Name == "BaseGame")
            {
                // Process wild multiplier for base game spins
                //this.WildMultiplierModule.ProcessWins(st, base.Rng, st.GetPayouts());
                this.JackpotModule.TrackWildCountForCurrentRound(st);
            }
        }

        public override void OnBonusGameComplete(IGameEventData evt, GameState st)
        {
            this.JackpotModule.ClearCumulativeWildCounter(st);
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
                InitializeFreeSpinMaxWin(st, preserveTotals: _isMaxWinStageActive);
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
            long cap = maxWinConfig.CalculateCap(baseWager);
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
            return 0;
        }

        private static void ResetFreeSpinMaxWin(GameState st)
        {
            st?.Tokens?.Set(Token.FreeSpinMaxWinHit, 0L);
            st?.Tokens?.Set(Token.FreeSpinMaxWinTotal, 0L);
            st?.Tokens?.Set(Token.FreeSpinMaxWinCapValue, 0L);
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

            long spinWin = GetFreeSpinEventPayout(st);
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

        private static long GetFreeSpinEventPayout(GameState st)
        {
            try
            {
                var payouts = st?.GetPayouts();
                if (payouts != null && payouts.Count > 0)
                {
                    long sum = payouts.Sum(p => p.Amount);
                    if (sum > 0)
                    {
                        return sum;
                    }
                }
            }
            catch
            {
            }

            return st?.Financials?.EventPayout ?? 0;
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

        private static bool HasRenderableSymbol(DisplayItem item)
        {
            SymbolConfig symbol = GetDisplayItemSymbol(item);
            if (symbol == null)
            {
                return false;
            }

            // Defensive guard in case engine uses negative IDs for placeholder markers.
            if (symbol.Id < 0)
            {
                return false;
            }

            return true;
        }

        private static SymbolConfig GetDisplayItemSymbol(DisplayItem item)
        {
            if (item == null)
            {
                return null;
            }

            SymbolConfig symbol = GetSymbolFromProperty(item, DisplayItemSymbolProperty);
            if (symbol != null)
            {
                return symbol;
            }

            symbol = GetSymbolFromField(item, DisplayItemSymbolField);
            if (symbol != null)
            {
                return symbol;
            }

            symbol = GetSymbolFromProperty(item, DisplayItemBaseSymbolProperty);
            if (symbol != null)
            {
                return symbol;
            }

            return GetSymbolFromField(item, DisplayItemBaseSymbolField);
        }

        private static SymbolConfig GetSymbolFromProperty(DisplayItem item, PropertyInfo property)
        {
            if (property == null || item == null)
            {
                return null;
            }

            try
            {
                return property.GetValue(item) as SymbolConfig;
            }
            catch
            {
                return null;
            }
        }

        private static SymbolConfig GetSymbolFromField(DisplayItem item, FieldInfo field)
        {
            if (field == null || item == null)
            {
                return null;
            }

            try
            {
                return field.GetValue(item) as SymbolConfig;
            }
            catch
            {
                return null;
            }
        }
    }
}