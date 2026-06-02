using System;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;

namespace Anvil.GameLogic.JackpotPickBonus
{
	[XmlRoot("Position")]
	public class JackpotPosition
	{
		[XmlAttribute("id")]
		public int id
		{
			get;
			set;
		}

		[XmlAttribute("value")]
		public string @value
		{
			get;
			set;
		}

		public JackpotPosition()
		{
			this.id = -1;
			this.@value = string.Empty;
		}

		public JackpotPosition(int id, string value)
		{
			this.id = id;
			this.@value = value;
		}
	}
}