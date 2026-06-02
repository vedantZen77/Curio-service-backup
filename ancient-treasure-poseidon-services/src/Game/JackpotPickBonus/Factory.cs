using Anvil.Slot.Engine.Bonus;
using Anvil.Slot.Engine.Configuration;
using System;

namespace Anvil.GameLogic.JackpotPickBonus
{
	public class Factory : IBonusGameFactory
	{
		public string Type
		{
			get
			{
				return "JackpotPick";
			}
		}

		public Factory()
		{
		}

		public IBonusGameController CreateController(EngineConfiguration engine, string name, string config)
		{
			return new Controller(JackpotPickBonusConfig.FromJson(engine, config));
		}
	}
}