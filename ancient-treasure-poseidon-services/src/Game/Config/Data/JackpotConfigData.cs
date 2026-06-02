using System;

namespace Anvil.GameLogic.Config.Data
{
	public class JackpotConfigData
	{
		public string[] Stages;

		public int[] WildsCollected;

		public uint[] JackpotWeight;

		public uint JackpotTotalWeight;

		public string TokenCounterName;

		public string TokenCumulativeCounterName;

		public string BonusName;

		public uint JackpotScalarTotalWeight;

		public uint JackpotScalarTriggerWeight;

		public JackpotConfigData()
		{
		}
	}
}