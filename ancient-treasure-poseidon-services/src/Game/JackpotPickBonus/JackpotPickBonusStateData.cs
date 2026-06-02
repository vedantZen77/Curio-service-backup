using Anvil.Slot.Engine.Bonus;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;

namespace Anvil.GameLogic.JackpotPickBonus
{
	public class JackpotPickBonusStateData : BonusStateData
	{
		[XmlAttribute("jackpotId")]
		public int JackpotId
		{
			get;
			set;
		}

		[XmlAttribute("lastPositionSelected")]
		public int LastPositionSelected
		{
			get;
			set;
		}

		[XmlAttribute("numPositions")]
		public int NumPositions
		{
			get;
			set;
		}

		[XmlArray("Positions")]
		[XmlArrayItem("Position")]
		public List<JackpotPosition> Positions
		{
			get;
			set;
		}

		[XmlArray("Deck")]
		[XmlArrayItem("Item")]
		public List<DeckElement> SelectionDeck
		{
			get;
			set;
		}

		[XmlAttribute("win")]
		public long WinAmount
		{
			get;
			set;
		}

		public JackpotPickBonusStateData()
		{
			this.LastPositionSelected = -1;
			this.JackpotId = -1;
			this.Positions = null;
		}
	}
}