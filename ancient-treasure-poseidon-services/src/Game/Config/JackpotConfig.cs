using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic.Config
{
	public class JackpotConfig
	{
		public int AchievementId
		{
			get;
		}

		public string BonusName
		{
			get;
		}

		public IReadOnlyList<string> EligibleStages
		{
			get;
		}

		public uint JackpotTotalWeight
		{
			get;
		}

		public int MaxCounterValue
		{
			get;
		}

		public uint ScalarTriggerFailWeight
		{
			get;
		}

		public uint ScalarTriggerSuccessWeight
		{
			get;
		}

		public int TokenCumulativeWildCounterId
		{
			get;
		}

		public int TokenWildCounterId
		{
			get;
		}

		public IReadOnlyDictionary<int, uint> TriggerWeights
		{
			get;
		}

		public JackpotConfig(EngineConfiguration config, JackpotConfigData data)
		{
			this.TokenWildCounterId = JackpotConfig.FindTokenId(data.TokenCounterName, config);
			this.TokenCumulativeWildCounterId = JackpotConfig.FindTokenId(data.TokenCumulativeCounterName, config);
			Dictionary<int, uint> nums = new Dictionary<int, uint>();
			for (int i = 0; i < (int)data.WildsCollected.Length; i++)
			{
				nums.Add(data.WildsCollected[i], data.JackpotWeight[i]);
				if (data.WildsCollected[i] >= this.MaxCounterValue)
				{
					this.MaxCounterValue = data.WildsCollected[i];
				}
			}
			this.TriggerWeights = nums;
			this.JackpotTotalWeight = data.JackpotTotalWeight;
			this.BonusName = data.BonusName;
			this.EligibleStages = data.Stages.ToList<string>();
			this.ScalarTriggerSuccessWeight = data.JackpotScalarTriggerWeight;
			this.ScalarTriggerFailWeight = data.JackpotScalarTotalWeight - data.JackpotScalarTriggerWeight;
		}

		private static int FindAchievementId(string name, EngineConfiguration config)
		{
			foreach (IAchievement achievement in config.Achievements)
			{
				if (achievement.Name.Equals(name))
					return achievement.Id;
			}
			throw new AnvilRuntimeException("Invalid achievement name: " + name);
		}

		private static int FindTokenId(string name, EngineConfiguration config)
		{
			return (config.Tokens.FirstOrDefault<TokenConfig>(x => x.Name.Equals(name)) ?? throw new AnvilRuntimeException("Invalid token name: " + name)).Id;
		}

		internal static void Validate(EngineConfiguration config, JackpotConfigData data, ConfigValidation validate)
		{
			validate.SetTitle("JackpotConfig");
			validate.GreaterThanOrEqualTo<int>("WildsCollected", data.WildsCollected, 0);
			validate.Distinct<int>("WildsCollected", data.WildsCollected);
			validate.Weights<int>("JackpotWeight", data.JackpotWeight, data.WildsCollected);
			validate.WithinRange<uint>("JackpotTotalWeight", data.JackpotTotalWeight, data.JackpotWeight.Max<uint>(), uint.MaxValue);
			validate.Token("TokenCounterName", data.TokenCounterName, config);
			validate.Token("TokenCumulativeCounterName", data.TokenCumulativeCounterName, config);
			validate.Stages("Stages", data.Stages, config);
		}
	}
}
