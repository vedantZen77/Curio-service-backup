using Anvil.Slot.Engine;
using Anvil.TestHarness.Slot.Diagnostics;
using Anvil.TestHarness.Slot.State;

namespace Plugin
{
    public class Diagnostic : AnvilDiagnosticModule
    {
        public override string Name { get { return "Custom"; } }

        public Diagnostic()
        {
        }

        public override void ProcessEvent(IGameEventData evt, ReadOnlyGameState st)
        {
        }
    }
}
