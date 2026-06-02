using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Core.Engine;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic
{
    public class DynamicCascadeGenerator : DisplayGenerator
    {
        private readonly CascadeGrowthConfig _cascadeGrowthConfig;

        public DynamicCascadeGenerator(DisplayGeneratorConfig config, CascadeGrowthConfig cascadeGrowthConfig = null) : base(config)
        {
            _cascadeGrowthConfig = cascadeGrowthConfig;
        }

        public override bool TryProcessCollapse(IRandom rng, ITestDataSection section, DisplaySeed input, IReadOnlyList<int> collapses, Display display, out int[][] output)
        {
            int[][] numArray;
            IReadOnlyList<ISymbolSet> symbolSets = this.Config.SymbolSets;
            output = new int[symbolSets.Count][];
            List<int>[] sets = DisplayGenerator.MapCollapseToSets(this.Config, collapses);
            bool flag = DisplayGenerator.TryGetTestDataCollapseSeed(this.Config, section, sets, out numArray);
            List<DisplayItem> displayItems = new List<DisplayItem>(display.Rows);
            bool flag1 = false;

            for (int i = 0; i < symbolSets.Count; i++)
            {
                ISymbolSet item = symbolSets[i];
                List<int> currentCollapses = sets[i];
                int explosionCount = currentCollapses.Count;

                // Safely get input seed for this reel
                IReadOnlyList<int> inputSeed = (i < input.Count) ? input[i] : null;

                if (explosionCount > 0)
                {
                    // Fill column items first to get the current display state
                    // displayItems[j] corresponds to mapping[i][j]
                    DisplayGenerator.FillDisplayItems(display, this.Config.Mapping[i], displayItems);
                    
                    // Calculate current density from the actual display state, not from seed
                    // This ensures we get the correct height on subsequent cascades
                    // The seed might have stale height information from previous cascades
                    // This fixes the bug where even-numbered cascades incorrectly add +1 growth
                    int currentDensity = CalculateCurrentHeightFromDisplayItems(displayItems);
                    int maxAllowedDensity = i < this.Config.Mapping.Count ? this.Config.Mapping[i].Count : 0;

                    // Decision logic for growth: use weighted probabilities if enabled, otherwise no growth
                    int targetDensity;
                    
                    if (_cascadeGrowthConfig != null && _cascadeGrowthConfig.EnableCascadeGrowth)
                    {
                        // Use weighted probabilities to determine next height
                        targetDensity = DetermineNextHeight(rng, currentDensity, maxAllowedDensity);
                    }
                    else
                    {
                        // No growth when cascade growth is disabled - maintain current density
                        targetDensity = currentDensity;
                    }
                    
                    int growth = targetDensity - currentDensity;

                    // If growth is needed, we create "dummy" explosions in inactive slots
                    if (growth > 0)
                    {
                        // Find the first INACTIVE symbol to determine where growth can happen
                        int growthIndex = 0;
                        while (growthIndex < displayItems.Count && displayItems[growthIndex].HasValidSymbol)
                        {
                            growthIndex++;
                        }

                        for (int g = 0; g < growth; g++)
                        {
                            int dummySlotIndex = growthIndex + g;
                            if (dummySlotIndex < displayItems.Count)
                            {
                                // IMPORTANT: Use a valid symbol to trick HasValidSymbol
                                // This moves the refill port into the previously inactive space
                                SymbolConfig[] currentSymbols = item.GetSymbols(inputSeed ?? Array.Empty<int>());
                                SymbolConfig validSymbol = currentSymbols.Length > 0 ? currentSymbols[0] : item.Symbols[0];
                                displayItems[dummySlotIndex].SetBaseSymbol(validSymbol);
                                
                                // MapCollapseToSets uses RELATIVE indices, so we add dummySlotIndex directly
                                currentCollapses.Add(dummySlotIndex);
                            }
                        }
                    }

                    // Update output seed based on the (possibly increased) explosion count
                    int totalRefillCount = currentCollapses.Count;
                    output[i] = (!flag || numArray[i] == null ? item.GenerateCollapseSeed(rng, inputSeed, totalRefillCount) : numArray[i]);

                    // Process the collapse for this set
                    if (currentCollapses.Count > 0)
                    {
                        if (flag && item.CollapseMode == CollapseMode.NotConfigured)
                        {
                            throw new Exception(string.Concat("Set ", item.Name, " does not support collapsing."));
                        }
                        flag1 = true;
                        
                        // CollapseSetItems uses RELATIVE indices to the items list
                        DisplayGenerator.CollapseSetItems(this.Config.MappingFlags[i], displayItems, currentCollapses, item.GetSymbols(output[i]));
                    }
                }
                else
                {
                    // We MUST assign a valid seed even if no explosions occurred
                    // This preserves the current reel position and ensures consistent DisplaySeed length for next cascade
                    output[i] = (!flag || numArray[i] == null ? item.GenerateCollapseSeed(rng, inputSeed, 0) : numArray[i]);
                }
            }

            return flag1;
        }

        /// <summary>
        /// Calculates the current height from the actual display items by counting valid symbols.
        /// This is more reliable than reading from the seed, which may have stale information
        /// from previous cascades, especially on even-numbered cascades.
        /// 
        /// Root cause of the bug: GetLength(inputSeed) reads height from the seed format,
        /// but on subsequent cascades, the seed's height field might not accurately reflect
        /// the actual display height due to how GenerateCollapseSeed encodes the height.
        /// By counting actual valid symbols in the display, we get the true current height.
        /// </summary>
        private int CalculateCurrentHeightFromDisplayItems(List<DisplayItem> displayItems)
        {
            // Count the number of valid symbols (non-empty slots) in this column
            // This represents the actual current height of the reel
            int validSymbolCount = 0;
            for (int i = 0; i < displayItems.Count; i++)
            {
                if (displayItems[i].HasValidSymbol)
                {
                    validSymbolCount++;
                }
            }
            
            return validSymbolCount;
        }

        private int DetermineNextHeight(IRandom rng, int currentHeight, int maxAllowedDensity)
        {
            // If current height is outside the configured range, fall back to normal behavior
            if (currentHeight < _cascadeGrowthConfig.MinHeight || currentHeight > _cascadeGrowthConfig.MaxHeight)
            {
                return Math.Min(currentHeight + 1, maxAllowedDensity);
            }

            // Look up the WeightedSet for this current height
            if (!_cascadeGrowthConfig.HeightTransitionSets.TryGetValue(currentHeight, out WeightedSet<int> transitionSet))
            {
                // If no transition set found, fall back to normal behavior
                return Math.Min(currentHeight + 1, maxAllowedDensity);
            }

            // Use RNG to select next height from weighted probabilities
            string rngKey = $"cascade-growth-height-{currentHeight}";
            int selectedHeight = transitionSet.GetItem(rng, rngKey);

            // CRITICAL: Ensure selected height is never less than current height
            // Cascade growth should only allow growth or staying the same, never shrinking
            // This is a safeguard in case the WeightedSet somehow contains invalid transitions
            if (selectedHeight < currentHeight)
            {
                // This should never happen if WeightedSet was built correctly, but add safeguard
                System.Diagnostics.Debug.WriteLine(
                    $"[CascadeGrowth] WARNING: Selected height {selectedHeight} is less than current height {currentHeight}. " +
                    $"Clamping to current height to prevent invalid height decrease."
                );
                selectedHeight = currentHeight;
            }

            // Clamp selected height to:
            // 1. Min/Max height from config
            // 2. Max allowed density (display mapping constraint)
            int clampedHeight = Math.Max(_cascadeGrowthConfig.MinHeight, 
                Math.Min(selectedHeight, _cascadeGrowthConfig.MaxHeight));
            clampedHeight = Math.Min(clampedHeight, maxAllowedDensity);
            
            // Final safeguard: ensure clamped height >= current height
            clampedHeight = Math.Max(clampedHeight, currentHeight);

            return clampedHeight;
        }
    }
}
