using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.GameLogic.Config;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine;
using Anvil.Slot.Engine.Configuration;
using Anvil.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic
{
    public class Max_waysModule
    {
        private List<Anvil.GameLogic.Config.Max_waysConfig> Max_waysConfig;

        public Max_waysModule(Max_waysConfigData[] reelSetConfigs)
        {
            this.Max_waysConfig = new List<Anvil.GameLogic.Config.Max_waysConfig>();
            Max_waysConfigData[] maxWaysConfigDataArray = reelSetConfigs;
            for (int i = 0; i < (int)maxWaysConfigDataArray.Length; i++)
            {
                Max_waysConfigData maxWaysConfigDatum = maxWaysConfigDataArray[i];
                this.Max_waysConfig.Add(new Anvil.GameLogic.Config.Max_waysConfig(maxWaysConfigDatum));
            }
        }

        internal void ClearTransientTokenValues(GameState st)
        {
            st.Tokens.Reset(Token.DensityType);
        }

        internal DisplayDensityConfig DetermineDensityConfiguration(GameState st, IRandom rng)
        {
            int index;
            Anvil.GameLogic.Config.Max_waysConfig maxWaysConfig = this.DetermineMax_waysConfig(st);
            if (!TestDataModule.TryGetDensityConfig(st, maxWaysConfig, out index))
            {
                index = maxWaysConfig.DisplayDensities.GetIndex(rng, "display density index");
            }
            st.Tokens.Set(Token.DensityType, (long)index);
            return maxWaysConfig.DisplayDensities.Items[index];
        }

        internal Anvil.GameLogic.Config.Max_waysConfig DetermineMax_waysConfig(GameState st)
        {
            string name = st.DisplayGenerator.Name;
            Anvil.GameLogic.Config.Max_waysConfig maxWaysConfig = this.Max_waysConfig.FirstOrDefault<Anvil.GameLogic.Config.Max_waysConfig>((Anvil.GameLogic.Config.Max_waysConfig x) => x.Display.Equals(name));
            if (maxWaysConfig == null)
            {
                throw new Exception(string.Concat("No density configuration found for reelset [", name, "]"));
            }
            return maxWaysConfig;
        }

        internal void ModifyDisplaySeed(GameState st, IRandom rng, DisplayGeneratorConfig config, int[][] seed)
        {
            string str;
            DisplayDensityConfig displayDensityConfig = this.DetermineDensityConfiguration(st, rng);
            int[] item = new int[displayDensityConfig.DensityProbabilitySets.Count];
            if (!st.TestData.TryGetValue(st.DisplayGenerator.Name, "seed", out str))
            {
                for (int i = 0; i < displayDensityConfig.DensityProbabilitySets.Count; i++)
                {
                    item[i] = displayDensityConfig.DensityProbabilitySets[i].GetItem(rng, "density probability");
                }
                for (int j = 0; j < (int)item.Length; j++)
                {
                    seed[j][1] = item[j];
                }
            }
            else
            {
                for (int k = 0; k < (int)item.Length; k++)
                {
                    item[k] = seed[k][1];
                }
            }
            int[] numArray = new int[(int)item.Length];
            for (int l = 0; l < (int)item.Length; l++)
            {
                IReadOnlyList<int> items = displayDensityConfig.DensityProbabilitySets[l].Items;
                int num = 0;
                while (num < items.Count)
                {
                    if (items[num] != item[l])
                    {
                        num++;
                    }
                    else
                    {
                        numArray[l] = num;
                        break;
                    }
                }
            }
            st.InGameProgress.Set("DensityIndices", numArray.ToDelimited<int>(','));

            // Segmented reel logic (Buy Feature only)
            long buyFeature = st.Tokens.Get(Token.BuyFeatureActive);
            // System.Console.WriteLine($"[DEBUG_CASCADE] ModifyDisplaySeed: BuyFeature={buyFeature}, Config='{config.Name}'");
            // System.Diagnostics.Debug.WriteLine($"[DEBUG_CASCADE] ModifyDisplaySeed: BuyFeature={buyFeature}, Config='{config.Name}'");

            if (buyFeature == 1L)
            {
                Anvil.GameLogic.Config.Max_waysConfig currentMaxWaysConfig = this.DetermineMax_waysConfig(st);
                
                // Heuristic: Check seed heights to distinguish Initial Spin vs Cascade
                // Initial Spin seeds have height >= 2 (Stack Height). Cascades usually have height 0 or 1.
                bool isInitialSpin = false;
                if (seed != null && seed.Length > 0)
                {
                    for (int m = 0; m < seed.Length; m++)
                    {
                        if (seed[m].Length > 1 && seed[m][1] >= 2)
                        {
                            isInitialSpin = true;
                            break;
                        }
                    }
                }

                if (isInitialSpin)
                {
                    // Initial Spin Logic: Segmented Seed Logic
                    // Ensures that when Buy Feature is active, the initial spin uses specific reel segments
                    // based on the stack height, guaranteeing valid outcomes for the feature start.
                    if (currentMaxWaysConfig.SegmentRanges != null && currentMaxWaysConfig.SegmentRanges.Count > 0)
                    {
                        // Determine target columns based on config name
                        // ReelSet8: Reels 1, 2, 3, 6 -> Indices 0, 1, 2, 5
                        // ReelSet9: Reels 2, 3, 5, 6 -> Indices 1, 2, 4, 5
                        System.Collections.Generic.HashSet<int> targetColumns = null;
                        
                        // Use currentMaxWaysConfig.Display as the source of truth for the ReelSet name
                        // config.Name passed from caller might be unreliable in some contexts (e.g. default fallback)
                        string activeReelSet = currentMaxWaysConfig.Display;
                        // System.Console.WriteLine($"[DEBUG_CASCADE] ModifyDisplaySeed: ActiveReelSet='{activeReelSet}' (derived from st.DisplayGenerator)");

                        if (activeReelSet == "ReelSet8")
                        {
                            targetColumns = new System.Collections.Generic.HashSet<int> { 0, 1, 2, 5 };
                        }
                        else if (activeReelSet == "ReelSet9")
                        {
                            targetColumns = new System.Collections.Generic.HashSet<int> { 1, 2, 4, 5 };
                        }

                        for (int m = 0; m < seed.Length; m++)
                        {
                            // Apply only if column is in target set (or if no specific targeting, apply to all? 
                            // Safest to apply only if targetColumns is defined to avoid regression on other sets if they ever use this path)
                            // However, previously it applied to ALL for ReelSet8. 
                            // If targetColumns is null, we skip? Or apply to all?
                            // User requirement implies specific targeting.
                            bool shouldApply = targetColumns != null && targetColumns.Contains(m);

                            if (shouldApply && seed[m].Length > 1)
                            {
                                int height = seed[m][1];
                                if (currentMaxWaysConfig.SegmentRanges.TryGetValue(height, out int[] range))
                                {
                                    int segStart = range[0];
                                    int segEnd = range[1];
                                    int segLength = segEnd - segStart + 1;
                                    
                                    // Adjust seed to fall within the specified segment range
                                    seed[m][0] = segStart + (Math.Abs(seed[m][0]) % segLength);
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}