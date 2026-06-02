using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.GameLogic.Config.Data;

namespace Anvil.GameLogic.Config
{
    public class MaxWinConfig
    {
        public bool Enabled { get; }
        public long Multiplier { get; }
        public string StageName { get; }

        public MaxWinConfig(EngineConfiguration engine, string stageName, MaxWinConfigData data)
        {
            if (data == null)
            {
                Enabled = false;
                Multiplier = 0;
                StageName = null;
                return;
            }

            Enabled = data.Enabled;
            Multiplier = data.Multiplier;
            StageName = stageName;
            if (Enabled)
            {
                ValidateStage(engine, stageName);
            }
        }

        public long CalculateCap(long baseWager)
        {
            if (!Enabled || Multiplier <= 0 || baseWager <= 0)
            {
                return 0;
            }
            return baseWager * Multiplier;
        }

        internal static void Validate(string parentName, MaxWinConfigData data, ConfigValidation validate)
        {
            if (data == null)
            {
                return;
            }
            validate.SetTitle($"{parentName}.MaxWin");
            if (data.Enabled)
            {
                validate.GreaterThan<long>("Multiplier", data.Multiplier, 0);
            }
        }

        private static void ValidateStage(EngineConfiguration engine, string stageName)
        {
            if (engine == null || string.IsNullOrEmpty(stageName))
            {
                return;
            }

            if (!engine.GameStages.IsDefined(stageName))
            {
                return;
            }

            GameStageConfig stage = engine.GameStages.Get(stageName);
            if (stage == null)
            {
                return;
            }

            if (stage.EngineState != EngineState.FreeSpin)
            {
                System.Diagnostics.Debug.WriteLine($"[MaxWinConfig] Warning: Stage '{stageName}' MaxWin configured but EngineState={stage.EngineState}, expected FreeSpin.");
            }
        }
    }
}

