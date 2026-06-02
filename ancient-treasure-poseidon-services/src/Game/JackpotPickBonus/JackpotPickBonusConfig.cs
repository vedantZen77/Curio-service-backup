using Anvil.Random;
using Anvil.Serialization;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;

namespace Anvil.GameLogic.JackpotPickBonus
{
	internal class JackpotPickBonusConfig
	{
		public int ItemsRequiredToWin
		{
			get;
		}

		public IReadOnlyList<uint> JackpotTypePickWeights
		{
			get;
		}

		public WeightedSet<string> JackpotTypes
		{
			get;
		}

		public IReadOnlyList<int> JackpotWinningValues
		{
			get;
		}

		public int NumPlayerOptions
		{
			get;
		}

		public int QuantityOfEachTypeForPadding
		{
			get;
		}

		public int QuantityOfWinningItem
		{
			get;
		}

		public uint WeightOfWinningItem
		{
			get;
		}

		private JackpotPickBonusConfig(JackpotPickBonusConfigData data)
		{
			this.JackpotTypes = new WeightedSet<string>(data.JackpotTypes, data.JackpotTypeWinWeights);
			this.JackpotWinningValues = data.JackpotTypeValues;
			this.JackpotTypePickWeights = data.JackpotTypePickWeights;
			this.NumPlayerOptions = data.NumPlayerPositions;
			this.JackpotTypePickWeights = new List<uint>(data.JackpotTypePickWeights);
			this.WeightOfWinningItem = data.WeightOfWinningItem;
			this.QuantityOfEachTypeForPadding = data.QuantityOfEachTypeForPadding;
			this.QuantityOfWinningItem = data.QuantityOfWinningItem;
			this.ItemsRequiredToWin = this.QuantityOfWinningItem + this.QuantityOfEachTypeForPadding;
		}

		public static JackpotPickBonusConfig FromJson(EngineConfiguration engine, string config)
		{
			if (string.IsNullOrWhiteSpace(config))
				throw new ArgumentNullException(nameof(config), "JackpotPick bonus config is null or empty. Ensure the Bonus entry in math.json has a nested 'Config' object.");
			return new JackpotPickBonusConfig(AnvilJson.Deserialize<JackpotPickBonusConfigData>(config));
		}
	}
}
