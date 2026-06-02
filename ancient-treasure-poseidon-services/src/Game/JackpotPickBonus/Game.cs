using Anvil.Core.Engine;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Bonus;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic.JackpotPickBonus
{
	internal class Game : IBonusGame
	{
		private readonly JackpotPickBonusConfig _config;

		private JackpotPickBonusStateData _state;

		public Game(JackpotPickBonusConfig config)
		{
			this._config = config;
			this._state = null;
		}

		public Type GetStateDataType() => typeof(JackpotPickBonusStateData);

		public BonusStateData SaveState() => this._state;

		public void RestoreState(BonusStateData state)
		{
			this._state = state as JackpotPickBonusStateData;
		}

		public Type GetRequestDataType() => typeof(JackpotPickBonusRequestData);

		public Type GetResponseDataType() => typeof(JackpotPickBonusResponseData);

		public BonusResponseData GenerateClientResponse()
		{
			return new JackpotPickBonusResponseData(this._state);
		}

		public BonusEvent ProcessRequest(BonusRequestData request)
		{
			return new JackpotPickBonusEventStateData(request as JackpotPickBonusRequestData);
		}

		public BonusRequestData GetNextEvent(IRandom rng, IReadOnlyList<string> config)
		{
			JackpotPickBonusRequestData nextEvent = new JackpotPickBonusRequestData();
			List<int> available = new List<int>();
			for (int i = 0; i < this._state.Positions.Count; i++)
			{
				if (this._state.Positions[i].value.Equals(string.Empty))
					available.Add(i);
			}
			nextEvent.ItemPicked = available.GetRandomItem<int>(rng, "Jackpot pick bonus position");
			return nextEvent;
		}

		public void StartBonus(GameState st, string extra, IRandom rng, ITestDataSection section)
		{
			this._state = new JackpotPickBonusStateData();
			this._state.NumPositions = this._config.NumPlayerOptions;
			this._state.Positions = new List<JackpotPosition>();
			for (int id = 0; id < this._state.NumPositions; id++)
				this._state.Positions.Add(new JackpotPosition(id, string.Empty));

			List<string> source = new List<string>();
			List<ulong> weights = new List<ulong>();
			for (int j = 0; j < this._config.QuantityOfEachTypeForPadding; j++)
			{
				for (int k = 0; k < this._config.JackpotTypes.Items.Count; k++)
				{
					source.Add(this._config.JackpotTypes.Items[k]);
					weights.Add((ulong)this._config.JackpotTypePickWeights[k]);
				}
			}

			string winningType;
			if (!TestDataModule.TryGetJackpotWinningType(section, out winningType, this._config.JackpotTypes.Items))
				winningType = this._config.JackpotTypes.GetItem(rng, "Jackpot types");
			source.Add(winningType);
			weights.Add((ulong)this._config.WeightOfWinningItem);

			this._state.SelectionDeck = new List<DeckElement>();
			this._state.SelectionDeck.AddRange(source.Select<string, DeckElement>((string x, int index) => new DeckElement(x, weights[index], 0)));
		}

		public BonusResult ProcessEvent(BonusEvent evt, GameState st, IRandom rng)
		{
			int index1 = this.ValidateSelection(evt);
			int pickNumber = this._state.Positions.Count<JackpotPosition>(x => !x.value.Equals(string.Empty));
			WeightedDeck<string> selectionDeck = this.GetSelectionDeck(this._state.SelectionDeck);
			int deckIndex;
			string result;
			if (!TestDataModule.TryGetJackpotPickResult(st.TestData, pickNumber, selectionDeck, out deckIndex, out result))
			{
				deckIndex = selectionDeck.GetIndex(rng, "deck index");
				result = selectionDeck.Items[deckIndex];
			}
			this._state.Positions[index1].value = result;
			this._state.LastPositionSelected = index1;
			this._state.SelectionDeck[deckIndex].used = 1;

			for (int index = 0; index < this._config.JackpotTypes.Items.Count; index++)
			{
				int capturedIndex = index;
				if (this._state.Positions.Count<JackpotPosition>(x => x.value.Equals(this._config.JackpotTypes.Items[capturedIndex])) == this._config.ItemsRequiredToWin)
				{
					for (int index2 = 0; index2 < this._config.JackpotTypes.Items.Count; index2++)
					{
						if (this._config.JackpotTypes.Items[index2].Equals(this._config.JackpotTypes.Items[capturedIndex]))
							this._state.WinAmount = (long)this._config.JackpotWinningValues[index2] * st.Bet.TotalWager;
					}
					return new BonusResult(this._state.WinAmount, true);
				}
			}
			return new BonusResult(0L, false);
		}

		private WeightedDeck<string> GetSelectionDeck(List<DeckElement> deckElements)
		{
			List<string> items = new List<string>();
			List<ulong> weights = new List<ulong>();
			List<int> usedIndexes = new List<int>();
			for (int i = 0; i < deckElements.Count; i++)
			{
				DeckElement element = deckElements[i];
				items.Add(element.value);
				weights.Add(element.weight);
				if (element.used == 1)
					usedIndexes.Add(i);
			}
			return new WeightedDeck<string>(items, weights, usedIndexes);
		}

		private int ValidateSelection(BonusEvent e)
		{
			int itemPicked = ((JackpotPickBonusEventStateData)e).ItemPicked;
			if (itemPicked < 0 || itemPicked >= this._state.Positions.Count)
				throw new AnvilRuntimeException(ErrorType.Bonus_ItemIsInvalid, $"Bonus item selected is invalid: {itemPicked}");
			if (!this._state.Positions[itemPicked].value.Equals(string.Empty))
				throw new AnvilRuntimeException(ErrorType.Bonus_ItemAlreadyPicked, $"Bonus item already selected: {itemPicked}");
			return itemPicked;
		}
	}
}
