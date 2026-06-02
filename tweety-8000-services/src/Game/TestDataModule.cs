using Anvil.Core.Engine;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic
{
    public static class TestDataModule
    {
        private const string DENSITY_ELEMENT = "Density";

        private const string DENSITY_TYPE_ATTR = "type";

        private const string TESTDATA_FREE_SPINS_CHOICE_ELEMENT = "FreeSpinsChoice";

        private const string TESTDATA_FREE_SPINS_CHOICE_PICK_ATTR = "pickIndex";

        internal static bool TryGetDensityConfig(GameState st, Max_waysConfig reelsetConfig, out int densityIndex)
        {
            if (!st.TestData.TryGetValue<int>("Density", "type", out densityIndex))
            {
                return false;
            }
            if (!Enumerable.Range(0, reelsetConfig.DisplayDensities.Items.Count).ToList<int>().Contains(densityIndex))
            {
                throw new AnvilRuntimeException(ErrorType.InvalidTestData, string.Format("Invalid density type index provided: {0}", densityIndex), null);
            }
            return true;
        }

        internal static bool TryGetFreeSpinsChoicePick(ITestDataSection section, out int pickIndex)
        {
            pickIndex = -1;
            if (section == null)
            {
                return false;
            }
            return TryFindFreeSpinsChoicePick(section, out pickIndex);
        }

        private static bool TryFindFreeSpinsChoicePick(ITestDataSection section, out int pickIndex)
        {
            pickIndex = -1;
            if (section == null || !section.IsValid)
            {
                return false;
            }

            // Direct attribute on the target section
            if (string.Equals(section.Name, TESTDATA_FREE_SPINS_CHOICE_ELEMENT, System.StringComparison.OrdinalIgnoreCase))
            {
                if (TryReadPickValue(section, TESTDATA_FREE_SPINS_CHOICE_PICK_ATTR, out pickIndex) ||
                    TryReadPickValue(section, "id", out pickIndex))
                {
                    return true;
                }
            }

            // Nested attribute syntax: <Parent><FreeSpinsChoice pickIndex="x" /></Parent>
            if (section.TryGetValue<int>(TESTDATA_FREE_SPINS_CHOICE_ELEMENT, TESTDATA_FREE_SPINS_CHOICE_PICK_ATTR, out pickIndex))
            {
                return true;
            }

            if (section.TryGetValue<int>(TESTDATA_FREE_SPINS_CHOICE_ELEMENT, "id", out pickIndex))
            {
                return true;
            }

            if (section.TryGetSection(TESTDATA_FREE_SPINS_CHOICE_ELEMENT, out var choiceSection))
            {
                if (TryFindFreeSpinsChoicePick(choiceSection, out pickIndex))
                {
                    return true;
                }
            }

            // Recurse through child sections
            if (section.Sections != null)
            {
                foreach (var child in section.Sections)
                {
                    if (TryFindFreeSpinsChoicePick(child, out pickIndex))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryReadPickValue(ITestDataSection section, string attribute, out int pickIndex)
        {
            pickIndex = -1;
            if (string.IsNullOrEmpty(attribute))
            {
                return false;
            }

            if (section.TryGetValue(attribute, out string value) && int.TryParse(value, out pickIndex))
            {
                return true;
            }

            if (section.TryGetValue<int>(attribute, out int intValue))
            {
                pickIndex = intValue;
                return true;
            }

            return false;
        }

    }
}