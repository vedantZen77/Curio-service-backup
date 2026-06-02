using Anvil.TestHarness.Interfaces;
using Anvil.TestHarness.Slot.Stats;

namespace Plugin
{
    public class StatsSummary : AnvilStatsSummary
    {
        public GameStats Custom { get; }

        public StatsSummary() : base()
        {
            Custom = new GameStats();
        }

        public override void MergeStats(ISimulatorStats simStats)
        {
            base.MergeStats(simStats);
            var stats = simStats as Stats;
            if (stats != null)
            {
                Custom.Merge(stats.Custom);
            }
        }
    }
}