using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using System.Collections.Generic;

namespace Anvil.GameLogic
{
    /// <summary>
    /// Custom payout processor that delegates Lines/Ways/Scatters to the built-in
    /// PayoutProcessor and adds cluster-based payout evaluation on top.
    /// </summary>
    public class ClusterPayoutProcessor : IPayoutProcessor
    {
        private readonly PayoutProcessor _baseProcessor;
        private readonly PayTableConfig _payTable;
        private readonly bool _suppressPaytableScatter;

        public string Name => _baseProcessor.Name;

        public ClusterPayoutProcessor(PayoutProcessorConfig config)
            : this(config, suppressPaytableScatter: false)
        {
        }

        /// <param name="suppressPaytableScatter">
        /// When true, removes pay-table Scatter wins (e.g. in FreeSpins so retrigger scatters do not pay cash and multiplier-bomb tumble finalization is correct).
        /// </param>
        public ClusterPayoutProcessor(PayoutProcessorConfig config, bool suppressPaytableScatter)
        {
            _baseProcessor = new PayoutProcessor(config);
            _payTable = config.PayTable;
            _suppressPaytableScatter = suppressPaytableScatter;
        }

        public List<PayoutResult> MatchWins(Display display)
        {
            List<PayoutResult> results = _baseProcessor.MatchWins(display);

            if (_suppressPaytableScatter)
            {
                results.RemoveAll(r => r.Type == WinResultType.Scatter);
            }

            if (_payTable != null)
            {
                results.AddRange(ClusterMatcher.MatchWins(display, _payTable));
            }

            return results;
        }
    }
}
