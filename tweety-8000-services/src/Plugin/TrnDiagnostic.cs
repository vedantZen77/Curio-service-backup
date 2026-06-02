using Anvil.TestHarness.Common;
using Anvil.TestHarness.Interfaces;
using Anvil.TestHarness.Slot;
using System.Collections.Generic;

namespace Plugin
{
    public class TrnDiagnostic : IDiagnosticModule
    {
        public string Name { get { return "Transaction"; } }

        public bool Enabled { get; private set; }

        private readonly List<IEventState> _trn;

        public TrnDiagnostic()
        {
            _trn = new List<IEventState>();
        }

        public void Configure(IDiagnosticModuleConfiguration config, object engine)
        {
            Enabled = config.Enabled;
        }

        public void ProcessEvent(IEventState e)
        {
            _trn.Add(e);

            var avl = e as AnvilEventState;
            var isComplete = avl.GameState.EngineState == Anvil.Slot.Engine.EngineState.BaseGame;

            if (isComplete)
                ReportTransaction();
        }

        private void ReportTransaction()
        {
            Logger.WriteLine();
            Logger.WriteLine($"Transaction Start");
            for (int i = 0; i < _trn.Count; ++i)
            {
                Logger.WriteLine(_trn[i].GetStatePacket());
            }
            Logger.WriteLine($"Transaction End");
            Logger.WriteLine();

            _trn.Clear();
        }

        public void OnShutdown()
        {
            ReportTransaction();
        }
    }
}