using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using System;
using System.Reflection;

namespace Anvil.GameLogic
{
    /// <summary>
    /// Simulates ante bet: scales only TotalWager (and EventWager) for balance deduction.
    /// BaseWager is left unchanged so paytable/win calculation uses base bet (same payout as normal mode).
    /// Uses AnteBetConfig (Enable, Multiplier) — same pattern as CascadeGrowthConfig. When enabled, factor = AnteBetConfig.Multiplier / Bet.Multiplier.
    /// </summary>
    public sealed class AnteBetAdjustment
    {
        private readonly AnteBetConfig _anteBetConfig;
        private readonly BetData _betConfig;
        private readonly decimal _anteFactor;

        /// <summary>
        /// Factor from AnteBetConfig (when Enable) and BetConfig: AnteBetConfig.Multiplier / Bet.Multiplier. When disabled, _anteFactor = 1.
        /// </summary>
        public AnteBetAdjustment(AnteBetConfig anteBetConfig, BetData betConfig)
        {
            _anteBetConfig = anteBetConfig ?? new AnteBetConfig(new AnteBetConfigData());
            _betConfig = betConfig ?? new BetData();
            int normal = _betConfig.Multiplier > 0 ? _betConfig.Multiplier : 10;
            if (!_anteBetConfig.Enable || _anteBetConfig.Multiplier <= 0)
            {
                _anteFactor = 1m;
            }
            else
            {
                _anteFactor = (decimal)_anteBetConfig.Multiplier / normal;
            }
            
        }

        /// <summary>True when mode indicates ante (e.g. strategy mode="1").</summary>
        public static bool IsAnteMode(object evt)
        {
            if (evt == null) return false;
            try
            {
                var prop = evt.GetType().GetProperty("ModeProfile", BindingFlags.Public | BindingFlags.Instance);
                if (prop == null) return false;
                var mode = prop.GetValue(evt);
                if (mode == null) return false;
                var valuesProp = mode.GetType().GetProperty("Values", BindingFlags.Public | BindingFlags.Instance);
                if (valuesProp == null) return false;
                var values = valuesProp.GetValue(mode) as System.Collections.IList;
                if (values == null || values.Count == 0) return false;
                var first = values[0];
                return first is int i && i == 1;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Factor to multiply TotalWager (charge) when ante is on. BaseWager is NOT scaled so paytable wins stay based on base bet.</summary>
        public decimal AnteFactor => _anteFactor;

        /// <summary>Apply: always sync BaseWager = TotalWager so PayoutType.BaseBet uses full stake (same payout scale whether ante enabled or not). When Enable and isAnte, scale TotalWager for charge and keep BaseWager = original TotalWager.</summary>
        public void ApplyToState(GameState st, bool isAnte)
        {
            if (st == null)
                return;
            try
            {
                if (_anteBetConfig.Enable && isAnte && _anteFactor != 1m)
                {
                    long totalBefore = GetBetTotalWager(st);
                    ScaleBet(st, _anteFactor);
                    ScaleLastRealWager(st, _anteFactor);
                    ScaleFinancials(st, _anteFactor);
                    long totalAfter = GetBetTotalWager(st);
                }
                else
                {
                    SyncBaseWagerToTotalWager(st);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AnteBetAdjustment] ApplyToState failed: {ex}");
            }
        }

        private static long GetBetTotalWager(GameState st)
        {
            if (st == null) return 0;
            object bet = GetPropertyValue(st, "Bet");
            if (bet == null) return 0;
            object data = GetFieldValue(bet, "_data") ?? bet;
            return GetMemberLong(data, "TotalWager");
        }

        /// <summary>Sync BaseWager = TotalWager so PayoutType.BaseBet uses same stake as TotalBet (fixes 10x payout scale: engine BaseWager = chip*num, paytable expects full bet).</summary>
        private static void SyncBaseWagerToTotalWager(GameState st)
        {
            SyncBetBaseToTotal(GetPropertyValue(st, "Bet"));
            object stateData = GetFieldValue(st, "_st");
            if (stateData != null)
                SyncBetBaseToTotal(GetPropertyValue(stateData, "LastRealWager"));
        }

        private static void SyncBetBaseToTotal(object bet)
        {
            if (bet == null) return;
            object data = GetFieldValue(bet, "_data") ?? bet;
            long totalWager = GetMemberLong(data, "TotalWager");
            if (totalWager <= 0) return;
            SetMemberLong(data, "BaseWager", totalWager);
        }

        private void ScaleBet(GameState st, decimal factor)
        {
            object bet = GetPropertyValue(st, "Bet");
            if (bet == null) return;
            object data = GetFieldValue(bet, "_data") ?? bet;
            long totalWager = GetMemberLong(data, "TotalWager");
            if (totalWager <= 0) return;
            long newTotal = (long)Math.Round((decimal)totalWager * factor);
            SetMemberLong(data, "TotalWager", newTotal);
            SetMemberLong(data, "BaseWager", totalWager);
        }

        private static void ScaleLastRealWager(GameState st, decimal factor)
        {
            object stateData = GetFieldValue(st, "_st");
            if (stateData == null) return;
            object lastReal = GetPropertyValue(stateData, "LastRealWager");
            if (lastReal == null) return;
            object data = GetFieldValue(lastReal, "_data") ?? lastReal;
            long totalWager = GetMemberLong(data, "TotalWager");
            if (totalWager <= 0) return;
            long newTotal = (long)Math.Round((decimal)totalWager * factor);
            SetMemberLong(data, "TotalWager", newTotal);
            SetMemberLong(data, "BaseWager", totalWager);
        }

        private static void ScaleFinancials(GameState st, decimal factor)
        {
            object fin = GetPropertyValue(st, "Financials");
            if (fin == null) return;
            object data = GetFieldValue(fin, "_data") ?? fin;
            long eventWager = GetMemberLong(data, "EventWager");
            if (eventWager <= 0) return;
            long newEventWager = (long)Math.Round((decimal)eventWager * factor);
            SetMemberLong(data, "EventWager", newEventWager);
        }

        private static object GetPropertyValue(object obj, string name)
        {
            if (obj == null || string.IsNullOrEmpty(name)) return null;
            var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return p?.GetValue(obj);
        }

        private static object GetFieldValue(object obj, string name)
        {
            if (obj == null || string.IsNullOrEmpty(name)) return null;
            var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return f?.GetValue(obj);
        }

        private static long GetMemberLong(object obj, string name)
        {
            if (obj == null) return 0;
            var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null) return Convert.ToInt64(p.GetValue(obj));
            var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return f != null ? Convert.ToInt64(f.GetValue(obj)) : 0;
        }

        private static void SetMemberLong(object obj, string name, long value)
        {
            if (obj == null) return;
            var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
            var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            f?.SetValue(obj, value);
        }
    }
}
