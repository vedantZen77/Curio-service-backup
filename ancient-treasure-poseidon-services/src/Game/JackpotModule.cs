using Anvil.Core.Engine;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Linq;

namespace Anvil.GameLogic
{
	public class JackpotModule
	{
		private FeaturesConfig _features;

		private JackpotConfig _jackpotConfig;

		public JackpotModule(EngineConfiguration config, JackpotConfigData data, FeaturesConfig features)
		{
			this._features = features;
			this._jackpotConfig = new JackpotConfig(config, data);
		}

		internal void TrackWildCountForCurrentRound(GameState st)
		{
			int count = st.Display.MatchSymbolFlags(SymbolFlags.Wild).Count;
			if (count <= 0)
				return;
			st.Tokens.Modify(this._jackpotConfig.TokenWildCounterId, (long)count);
			st.Tokens.Modify(this._jackpotConfig.TokenCumulativeWildCounterId, (long)count);
		}

		internal void ClearTransientTokenValues(IGameEventData evt, GameState st)
		{
			st.Tokens.Set(this._jackpotConfig.TokenWildCounterId, 0L);
			if (evt.EventType != GameEventType.Spin)
				return;
			st.Tokens.Reset((Enum)Token.JackpotTriggered);
			st.Tokens.Reset((Enum)Token.JackpotType);
		}

		internal void ClearCumulativeWildCounter(GameState st)
		{
			st.Tokens.Set(this._jackpotConfig.TokenCumulativeWildCounterId, 0L);
		}

		private bool IsEligibleToTriggerJackpot(GameState st, IRandom rng, IBetSettings betSettings)
		{
			int key = Math.Min((int)st.Tokens.Get(this._jackpotConfig.TokenWildCounterId), this._jackpotConfig.MaxCounterValue);
			uint triggerWeight;
			if (!this._jackpotConfig.TriggerWeights.TryGetValue(key, out triggerWeight))
				throw new AnvilRuntimeException($"Invalid number of wilds found, no trigger weight configured for: {key}");
			bool mustTrigger;
			if (!TestDataModule.TryGetJackpotTrigger(st, out mustTrigger))
				mustTrigger = new WeightedTrigger((ulong)(this._jackpotConfig.JackpotTotalWeight - triggerWeight), (ulong)triggerWeight).IsTrue(rng, "eligible for a jackpot");
			return mustTrigger;
		}

		public bool TryTrigger(GameState st, IRandom rng, IBetSettings betSettings)
		{
			if (!this._features.JackpotEnabled || !this._jackpotConfig.EligibleStages.Contains<string>(st.Stage.Name) || !this.IsEligibleToTriggerJackpot(st, rng, betSettings))
				return false;
			st.AwardBonusGame(this._jackpotConfig.BonusName);
			st.InGameProgress.Set("JackpotTriggeredBy", st.Stage.Name);
			return true;
		}
	}
}
