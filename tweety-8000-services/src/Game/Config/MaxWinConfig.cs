using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.GameLogic.Config.Data;

namespace Anvil.GameLogic.Config
{
    public class MaxWinConfig
    {
        public bool Enabled { get; }
        public long Multiplier { get; }
        public long NormalMultiplier { get; }
        public long AnteMultiplier { get; }
        public string StageName { get; }

        public MaxWinConfig(EngineConfiguration engine, string stageName, MaxWinConfigData data)
        {
            if (data == null)
            {
                Enabled = false;
                Multiplier = 0;
                NormalMultiplier = 0;
                AnteMultiplier = 0;
                StageName = null;
                return;
            }

            Enabled = data.Enabled;
            Multiplier = data.Multiplier;
            NormalMultiplier = data.NormalMultiplier;
            AnteMultiplier = data.AnteMultiplier;
            StageName = stageName;
            if (Enabled)
            {
                ValidateStage(engine, stageName);
            }
        }

        public long CalculateCap(long baseWager, bool isAnteMode)
        {
            long effectiveMultiplier = ResolveMultiplier(isAnteMode);
            if (!Enabled || effectiveMultiplier <= 0 || baseWager <= 0)
            {
                return 0;
            }

            try
            {
                checked
                {
                    return baseWager * effectiveMultiplier;
                }
            }
            catch (System.OverflowException)
            {
                return long.MaxValue;
            }
        }

        // Backward-compatible overload for older call-sites.
        public long CalculateCap(long baseWager)
        {
            return CalculateCap(baseWager, isAnteMode: false);
        }

        public long ResolveMultiplier(bool isAnteMode)
        {
            long normal = (NormalMultiplier > 0) ? NormalMultiplier : Multiplier;
            if (!isAnteMode)
            {
                return normal;
            }

            if (AnteMultiplier > 0)
            {
                return AnteMultiplier;
            }

            return normal;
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
                bool hasLegacy = data.Multiplier > 0;
                bool hasNormal = data.NormalMultiplier > 0;
                bool hasAnte = data.AnteMultiplier > 0;

                if (hasNormal)
                {
                    validate.GreaterThan<long>("NormalMultiplier", data.NormalMultiplier, 0);
                }
                if (hasAnte)
                {
                    validate.GreaterThan<long>("AnteMultiplier", data.AnteMultiplier, 0);
                }
                if (hasLegacy)
                {
                    validate.GreaterThan<long>("Multiplier", data.Multiplier, 0);
                }

                // Must have at least one usable source multiplier.
                if (!hasLegacy && !hasNormal && !hasAnte)
                {
                    validate.GreaterThan<long>("Multiplier", data.Multiplier, 0);
                }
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

