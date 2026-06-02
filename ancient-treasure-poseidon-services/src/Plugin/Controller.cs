using Anvil.TestHarness.Interfaces;

namespace Plugin
{
    public class Controller : ISimulatorStatsController
    {
        public Controller()
        {

        }

        public ISimulatorOutput CreateOutput()
        {
            return new Output();
        }

        public ISimulatorStats CreateStats()
        {
            return new Stats();
        }

        public ISimulatorStatsSummary CreateStatsSummary()
        {
            return new StatsSummary();
        }
    }
}
