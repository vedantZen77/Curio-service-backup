using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config.Data;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic.Config
{
    /// <summary>
    /// Ante bet configuration: enable/disable, multiplier when ante is on, and reel sets for ante (dense scatter).
    /// When Enable is true, mode from spin request (ModeItems 0/1) controls scaling and reel selection.
    /// </summary>
    public class AnteBetConfig
    {
        public bool Enable { get; }
        public int Multiplier { get; }
        /// <summary>Reel set names for ante mode (e.g. ReelSet8, ReelSet9). Empty when not configured.</summary>
        public IReadOnlyList<string> AnteReelSetNames { get; }
        /// <summary>Weights for AnteReelSetNames. Same count as AnteReelSetNames.</summary>
        public IReadOnlyList<uint> AnteReelSetWeights { get; }
        /// <summary>Reel set names for free spins entered through ante mode.</summary>
        public IReadOnlyList<string> AnteFreeSpinReelSetNames { get; }
        /// <summary>Weights for AnteFreeSpinReelSetNames. Same count as AnteFreeSpinReelSetNames.</summary>
        public IReadOnlyList<uint> AnteFreeSpinReelSetWeights { get; }

        public AnteBetConfig(AnteBetConfigData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            Enable = data.Enable;
            Multiplier = data.Multiplier > 0 ? data.Multiplier : 20;

            if (data.AnteReelSetNames != null && data.AnteReelSetWeights != null &&
                data.AnteReelSetNames.Length == data.AnteReelSetWeights.Length &&
                data.AnteReelSetNames.Length > 0 &&
                data.AnteReelSetWeights.All(w => w > 0))
            {
                AnteReelSetNames = data.AnteReelSetNames.ToList();
                AnteReelSetWeights = data.AnteReelSetWeights.Select(w => (uint)w).ToList();
            }
            else
            {
                AnteReelSetNames = new List<string>();
                AnteReelSetWeights = new List<uint>();
            }

            if (data.AnteFreeSpinReelSetNames != null && data.AnteFreeSpinReelSetWeights != null &&
                data.AnteFreeSpinReelSetNames.Length == data.AnteFreeSpinReelSetWeights.Length &&
                data.AnteFreeSpinReelSetNames.Length > 0 &&
                data.AnteFreeSpinReelSetWeights.All(w => w > 0))
            {
                AnteFreeSpinReelSetNames = data.AnteFreeSpinReelSetNames.ToList();
                AnteFreeSpinReelSetWeights = data.AnteFreeSpinReelSetWeights.Select(w => (uint)w).ToList();
            }
            else
            {
                AnteFreeSpinReelSetNames = new List<string>();
                AnteFreeSpinReelSetWeights = new List<uint>();
            }
        }

        public static void Validate(EngineConfiguration engineConfig, AnteBetConfigData data, ConfigValidation validate)
        {
            if (data == null)
                return;

            if (data.Enable && data.Multiplier <= 0)
                validate.AddError("AnteBetConfig", "Multiplier must be greater than 0 when Enable is true");

            if (data.Enable && data.AnteReelSetNames != null && data.AnteReelSetWeights != null)
            {
                if (data.AnteReelSetNames.Length != data.AnteReelSetWeights.Length)
                    validate.AddError("AnteBetConfig", "AnteReelSetNames and AnteReelSetWeights must have the same length");
                if (data.AnteReelSetWeights.Any(w => w <= 0))
                    validate.AddError("AnteBetConfig", "AnteReelSetWeights must all be greater than 0");
            }

            if (data.Enable && data.AnteFreeSpinReelSetNames != null && data.AnteFreeSpinReelSetWeights != null)
            {
                if (data.AnteFreeSpinReelSetNames.Length != data.AnteFreeSpinReelSetWeights.Length)
                    validate.AddError("AnteBetConfig", "AnteFreeSpinReelSetNames and AnteFreeSpinReelSetWeights must have the same length");
                if (data.AnteFreeSpinReelSetWeights.Any(w => w <= 0))
                    validate.AddError("AnteBetConfig", "AnteFreeSpinReelSetWeights must all be greater than 0");
            }
        }
    }
}
