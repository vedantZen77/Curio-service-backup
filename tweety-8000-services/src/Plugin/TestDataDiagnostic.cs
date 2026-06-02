using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.TestHarness.Common;
using Anvil.TestHarness.Slot;
using Anvil.TestHarness.Slot.Diagnostics;
using Anvil.TestHarness.Slot.State;
using System;

namespace Plugin
{
    public class TestDataDiagnostic : AnvilDiagnosticModule
    {
        private TestDataWriter _writer;

        public override string Name => "TestData";

        public override void Configure(string json, EngineConfiguration engine)
        {
            _writer = new TestDataWriter();
            _writer.Configure(engine);
        }

        public override void ProcessEvent(IGameEventData evt, ReadOnlyGameState st)
        {
            var e = new AnvilEventState(
                st.Financials.EventWager,
                st.Financials.EventPayout,
                st.Stage.State.EngineState == EngineState.BaseGame,
                evt, st);

            Logger.Write("TestData: ");
            Logger.WriteLine(_writer.Convert(e, "TestMode"));

            //Console.ReadKey();
        }
    }
}