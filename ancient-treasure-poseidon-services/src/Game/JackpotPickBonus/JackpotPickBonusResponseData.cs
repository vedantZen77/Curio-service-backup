using Anvil.Slot.Engine.Bonus;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;

namespace Anvil.GameLogic.JackpotPickBonus
{
	public class JackpotPickBonusResponseData : BonusResponseData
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

		[XmlAttribute("win")]
		public long WinAmount
		{
			get;
			set;
		}

		public JackpotPickBonusResponseData()
		{
		}

		public JackpotPickBonusResponseData(JackpotPickBonusStateData state)
		{
			this.NumPositions = state.NumPositions;
			this.LastPositionSelected = state.LastPositionSelected;
			this.WinAmount = state.WinAmount;
			this.JackpotId = state.JackpotId;
			this.Positions = state.Positions;
		}
	}
}