using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Anvil.GameLogic.Config
{
    public class DisplayDensityConfig
    {
        public IReadOnlyList<WeightedSet<int>> DensityProbabilitySets
        {
            get;
        }

        public DisplayDensityConfig(DisplayDensityConfigData data)
        {
            List<WeightedSet<int>> weightedSets = new List<WeightedSet<int>>();
            uint[][] densityWeights = data.DensityWeights;
            
            // Validate array lengths to prevent ArgumentOutOfRangeException
            if (data.Density == null || data.Density.Length == 0)
            {
                throw new ArgumentException("Density array cannot be null or empty");
            }
            
            for (int i = 0; i < (int)densityWeights.Length; i++)
            {
                uint[] numArray = densityWeights[i];
                
                // Validate that each density weights row has the same length as Density array
                if (numArray.Length != data.Density.Length)
                {
                    throw new ArgumentException($"DensityWeights[{i}] has {numArray.Length} elements, but Density array has {data.Density.Length} elements. They must match.");
                }
                
                weightedSets.Add(new WeightedSet<int>(data.Density, numArray));
            }
            this.DensityProbabilitySets = weightedSets;
        }
    }
}