using System;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;

namespace Anvil.GameLogic.JackpotPickBonus
{
	public class DeckElement
	{
		[XmlAttribute("used")]
		public int used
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

		[XmlAttribute("weight")]
		public ulong weight
		{
			get;
			set;
		}

		public DeckElement()
		{
		}

		public DeckElement(string value, ulong weight, int used)
		{
			this.@value = value;
			this.weight = weight;
			this.used = used;
		}
	}
}