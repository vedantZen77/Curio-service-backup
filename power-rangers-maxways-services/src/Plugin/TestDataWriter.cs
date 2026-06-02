using Anvil.Slot.Engine;
using Anvil.TestHarness.Slot;
using Anvil.TestHarness.Slot.Output;
using System.Xml;
using Anvil.Utils;

namespace Plugin
{
    public class TestDataWriter : AnvilTestDataWriter
    {
        public override void ExtendSpinElements(XmlWriter writer, AnvilEventState e, string tag)
        {
            // No special spin elements needed for this game
        }

        public override void ExtendBonusElements(XmlWriter writer, AnvilEventState e, string tag)
        {
            // No bonus elements needed for this game
        }

        public override void WriteDisplayRoundElement(XmlWriter writer, AnvilEventState e, IReadOnlySpinResult spin)
        {
        }
    }
}