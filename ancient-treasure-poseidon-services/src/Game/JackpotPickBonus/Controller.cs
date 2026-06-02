using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Bonus;
using System;

namespace Anvil.GameLogic.JackpotPickBonus
{
	internal class Controller : IBonusGameController
	{
		private readonly JackpotPickBonusConfig _config;

		public Controller(JackpotPickBonusConfig config)
		{
			this._config = config;
		}

		public IBonusGame CreateGame()
		{
			return new Game(this._config);
		}

		public void LinkEffects(IEffects effects)
		{
		}
	}
}