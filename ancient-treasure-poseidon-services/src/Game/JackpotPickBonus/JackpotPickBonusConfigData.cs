using System;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.JackpotPickBonus
{
	internal class JackpotPickBonusConfigData
	{
		public uint[] JackpotTypePickWeights
		{
			get;
			set;
		}

		public string[] JackpotTypes
		{
			get;
			set;
		}

		public int[] JackpotTypeValues
		{
			get;
			set;
		}

		public uint[] JackpotTypeWinWeights
		{
			get;
			set;
		}

		public int NumPlayerPositions
		{
			get;
			set;
		}

		public int QuantityOfEachTypeForPadding
		{
			get;
			set;
		}

		public int QuantityOfWinningItem
		{
			get;
			set;
		}

		public uint WeightOfWinningItem
		{
			get;
			set;
		}

		public JackpotPickBonusConfigData()
		{
		}
	}
}