using Anvil.Slot.Engine;
using Anvil.TestHarness.Slot;
using Anvil.TestHarness.Slot.Stats;
using System.Collections.Generic;

namespace Plugin
{
    public class Stats : AnvilStats
    {
        public GameStats Custom { get; }

        public Stats() : base()
        {
            Custom = new GameStats();
        }

        public override void OnEventComplete(AnvilEventState e)
        {

        }

    }
}
