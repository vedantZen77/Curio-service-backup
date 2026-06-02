using Anvil.TestHarness.Interfaces;
using Anvil.TestHarness.Slot;

namespace Plugin
{
    public class Factory : IAnvilStatsFactory
    {
        public void Configure(ISimulatorConfiguration config, ISessionInfo session)
        {

        }

        public ISimulatorStatsController CreateController()
        {
            return new Controller();
        }
    }
}
