using Anvil.Core.Engine;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;

namespace Anvil.GameLogic
{
    public class Strategy : IStrategy
    {
        public void Configure(EngineConfiguration engine, IReadOnlyKeyValueSet config)
        {

        }

        public IGameEventData GetNextEventData(GameState st, IBetStrategy bet, IRandom rng)
        {
            return null;
        }
    }
}
