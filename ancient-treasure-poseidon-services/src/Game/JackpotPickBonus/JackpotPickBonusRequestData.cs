using Anvil.Slot.Engine.Bonus;
using System;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;

namespace Anvil.GameLogic.JackpotPickBonus
{
	[XmlRoot("Request")]
	public class JackpotPickBonusRequestData : BonusRequestData
	{
		[XmlAttribute("id")]
		public int ItemPicked
		{
			get;
			set;
		}

		public JackpotPickBonusRequestData()
		{
		}
	}
}