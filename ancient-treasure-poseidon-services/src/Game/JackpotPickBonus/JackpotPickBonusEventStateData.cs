using Anvil.Slot.Engine.Bonus;
using System;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.JackpotPickBonus
{
	public class JackpotPickBonusEventStateData : BonusEvent
	{
		public int ItemPicked
		{
			get;
			set;
		}

		public JackpotPickBonusEventStateData()
		{
			this.ItemPicked = -1;
		}

		public JackpotPickBonusEventStateData(JackpotPickBonusRequestData eventData)
		{
			this.ItemPicked = eventData.ItemPicked;
		}
	}
}