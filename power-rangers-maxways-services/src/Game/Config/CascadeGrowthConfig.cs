using Anvil.Core.Engine;
using Anvil.Core.Engine.Configuration;
using Anvil.Core.Engine.Exceptions;
using Anvil.GameLogic.Config.Data;
using Anvil.Random;
using Anvil.Slot.Engine.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Anvil.GameLogic.Config
{
    public class CascadeGrowthConfig
    {
        public bool EnableCascadeGrowth { get; }
        public int MinHeight { get; }
        public int MaxHeight { get; }
        
        // Dictionary mapping current height to WeightedSet for next height selection
        // Key: current height, Value: WeightedSet<int> for selecting next height
        public IReadOnlyDictionary<int, WeightedSet<int>> HeightTransitionSets { get; }

        public CascadeGrowthConfig(CascadeGrowthConfigData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            EnableCascadeGrowth = data.EnableCascadeGrowth;
            MinHeight = data.MinHeight;
            MaxHeight = data.MaxHeight;

            if (!EnableCascadeGrowth)
            {
                HeightTransitionSets = new Dictionary<int, WeightedSet<int>>();
                return;
            }

            // Strict validation must run BEFORE converting rows into WeightedSet<int>
            // This prevents invalid configurations from causing runtime errors during gameplay
            try
            {
                ValidateCascadeConfig(data);
            }
            catch (Exception ex)
            {
                // Wrap validation exceptions in AnvilRuntimeException for proper error handling
                // This ensures configuration errors are clearly identified and logged
                throw new AnvilRuntimeException(
                    $"Invalid Cascade Growth Config: {ex.Message}",
                    ex
                );
            }

            // Validate and convert growth matrix to WeightedSet dictionary
            Dictionary<int, WeightedSet<int>> transitionSets = new Dictionary<int, WeightedSet<int>>();
            
            int heightRange = MaxHeight - MinHeight + 1;

            // Each row in the matrix corresponds to a current height
            // Row index 0 = height MinHeight, Row index 1 = height MinHeight+1, etc.
            for (int rowIndex = 0; rowIndex < data.GrowthMatrix.Length; rowIndex++)
            {
                int currentHeight = MinHeight + rowIndex;
                
                if (currentHeight > MaxHeight)
                {
                    throw new ArgumentException($"GrowthMatrix has too many rows. Expected rows for heights {MinHeight} to {MaxHeight}, but found row for height {currentHeight}");
                }

                int[] rowWeights = data.GrowthMatrix[rowIndex];
                
                if (rowWeights == null || rowWeights.Length != heightRange)
                {
                    throw new ArgumentException($"GrowthMatrix[{rowIndex}] must have exactly {heightRange} entries (one for each height from {MinHeight} to {MaxHeight})");
                }

                // Check if all weights are zero
                if (rowWeights.All(w => w == 0))
                {
                    throw new ArgumentException($"GrowthMatrix[{rowIndex}] (height {currentHeight}) cannot have all weights equal to zero");
                }

                // Build arrays for WeightedSet: possible heights and their weights
                // IMPORTANT: Only include target heights >= currentHeight to prevent height decreases
                // Cascade growth should only allow growth or staying the same, never shrinking
                List<int> possibleHeights = new List<int>();
                List<uint> weights = new List<uint>();

                for (int colIndex = 0; colIndex < rowWeights.Length; colIndex++)
                {
                    int targetHeight = MinHeight + colIndex;
                    uint weight = (uint)Math.Max(0, rowWeights[colIndex]); // Ensure non-negative

                    // Only include target heights that are >= currentHeight
                    // This prevents invalid transitions like 4 -> 3 (height decrease)
                    if (weight > 0 && targetHeight >= currentHeight)
                    {
                        possibleHeights.Add(targetHeight);
                        weights.Add(weight);
                    }
                }

                // If no valid weights after filtering, this is an error
                if (possibleHeights.Count == 0)
                {
                    throw new ArgumentException(
                        $"GrowthMatrix[{rowIndex}] (height {currentHeight}) has no valid positive weights " +
                        $"that allow growth or staying the same. All weights for heights >= {currentHeight} are zero. " +
                        $"Cascade growth cannot decrease height (e.g., {currentHeight} -> {currentHeight - 1} is invalid)."
                    );
                }

                // Create WeightedSet for this current height
                transitionSets[currentHeight] = new WeightedSet<int>(possibleHeights, weights);
            }

            // Ensure we have entries for all heights from MinHeight to MaxHeight
            for (int height = MinHeight; height <= MaxHeight; height++)
            {
                if (!transitionSets.ContainsKey(height))
                {
                    throw new ArgumentException($"GrowthMatrix is missing row for height {height}");
                }
            }

            HeightTransitionSets = transitionSets;
        }

        /// <summary>
        /// Validates cascade growth configuration with strict rules.
        /// This method performs comprehensive validation to prevent runtime errors and ensure
        /// the growth matrix is correctly structured for weighted probability selection.
        /// </summary>
        /// <param name="data">The cascade growth configuration data to validate</param>
        /// <exception cref="ArgumentException">Thrown when validation fails with detailed error message</exception>
        private static void ValidateCascadeConfig(CascadeGrowthConfigData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data), "CascadeGrowthConfigData cannot be null");
            }

            // Validation Rule 1: minHeight > 0
            // Prevents invalid height ranges and division by zero errors
            if (data.MinHeight <= 0)
            {
                throw new ArgumentException($"MinHeight must be greater than 0, but was {data.MinHeight}");
            }

            // Validation Rule 2: maxHeight >= minHeight
            // Ensures valid height range (prevents negative or zero range calculations)
            if (data.MaxHeight < data.MinHeight)
            {
                throw new ArgumentException($"MaxHeight ({data.MaxHeight}) must be greater than or equal to MinHeight ({data.MinHeight})");
            }

            // Compute expected range for matrix dimensions
            // This is used to validate that the growth matrix has the correct number of rows and columns
            int range = data.MaxHeight - data.MinHeight + 1;

            // Validation Rule 3: growthMatrix is not null
            // Prevents NullReferenceException when accessing matrix rows
            if (data.GrowthMatrix == null)
            {
                throw new ArgumentException("GrowthMatrix cannot be null when EnableCascadeGrowth is true");
            }

            // Validation Rule 4: growthMatrix.Count == range
            // Ensures we have exactly one row for each height in the range
            // Missing rows would cause KeyNotFoundException during height transitions
            if (data.GrowthMatrix.Length != range)
            {
                throw new ArgumentException(
                    $"GrowthMatrix must have exactly {range} rows (one for each height from {data.MinHeight} to {data.MaxHeight}), " +
                    $"but found {data.GrowthMatrix.Length} rows"
                );
            }

            // Validate each row in the matrix
            for (int rowIndex = 0; rowIndex < data.GrowthMatrix.Length; rowIndex++)
            {
                int currentHeight = data.MinHeight + rowIndex;

                // Validation Rule 5: Each row is not null
                // Prevents NullReferenceException when accessing row elements
                int[] row = data.GrowthMatrix[rowIndex];
                if (row == null)
                {
                    throw new ArgumentException(
                        $"GrowthMatrix[{rowIndex}] (height {currentHeight}) cannot be null. " +
                        "Each row must be a valid array of weights."
                    );
                }

                // Validation Rule 6: Each row length == range
                // Ensures each row has weights for all possible target heights
                // Mismatched lengths would cause IndexOutOfRangeException or incorrect probability calculations
                if (row.Length != range)
                {
                    throw new ArgumentException(
                        $"GrowthMatrix[{rowIndex}] (height {currentHeight}) must have exactly {range} entries " +
                        $"(one weight for each target height from {data.MinHeight} to {data.MaxHeight}), " +
                        $"but found {row.Length} entries"
                    );
                }

                // Validation Rule 7: At least one weight > 0 in each row
                // Prevents impossible transitions where no next height can be selected
                // All-zero rows would cause WeightedSet creation to fail or return invalid results
                bool hasPositiveWeight = false;
                for (int colIndex = 0; colIndex < row.Length; colIndex++)
                {
                    if (row[colIndex] > 0)
                    {
                        hasPositiveWeight = true;
                        break;
                    }
                }

                if (!hasPositiveWeight)
                {
                    throw new ArgumentException(
                        $"GrowthMatrix[{rowIndex}] (height {currentHeight}) cannot have all weights equal to zero. " +
                        "At least one weight must be greater than 0 to allow height transitions."
                    );
                }

                // Validation Rule 8: No negative weights
                // Negative weights are mathematically invalid for probability calculations
                // They would cause incorrect probability distributions or WeightedSet creation failures
                for (int colIndex = 0; colIndex < row.Length; colIndex++)
                {
                    if (row[colIndex] < 0)
                    {
                        int targetHeight = data.MinHeight + colIndex;
                        throw new ArgumentException(
                            $"GrowthMatrix[{rowIndex}][{colIndex}] (height {currentHeight} -> {targetHeight}) contains negative weight {row[colIndex]}. " +
                            "All weights must be non-negative integers."
                        );
                    }
                }
            }
        }

        public static void Validate(EngineConfiguration engineConfig, CascadeGrowthConfigData data, ConfigValidation validate)
        {
            if (data == null)
                return;

            if (data.EnableCascadeGrowth)
            {
                if (data.MinHeight <= 0)
                {
                    validate.AddError("CascadeGrowthConfig", "MinHeight must be greater than 0");
                }

                if (data.MaxHeight < data.MinHeight)
                {
                    validate.AddError("CascadeGrowthConfig", "MaxHeight must be greater than or equal to MinHeight");
                }

                int heightRange = data.MaxHeight - data.MinHeight + 1;

                if (data.GrowthMatrix == null || data.GrowthMatrix.Length == 0)
                {
                    validate.AddError("CascadeGrowthConfig", "GrowthMatrix cannot be null or empty when EnableCascadeGrowth is true");
                    return;
                }

                // Validate matrix dimensions
                if (data.GrowthMatrix.Length != heightRange)
                {
                    validate.AddError("CascadeGrowthConfig", $"GrowthMatrix must have {heightRange} rows (one for each height from {data.MinHeight} to {data.MaxHeight})");
                }

                // Validate each row
                for (int i = 0; i < data.GrowthMatrix.Length; i++)
                {
                    int[] row = data.GrowthMatrix[i];
                    if (row == null)
                    {
                        validate.AddError("CascadeGrowthConfig", $"GrowthMatrix[{i}] cannot be null");
                        continue;
                    }

                    if (row.Length != heightRange)
                    {
                        validate.AddError("CascadeGrowthConfig", $"GrowthMatrix[{i}] must have {heightRange} entries");
                        continue;
                    }

                    // Check if all weights are zero
                    if (row.All(w => w == 0))
                    {
                        validate.AddError("CascadeGrowthConfig", $"GrowthMatrix[{i}] (height {data.MinHeight + i}) cannot have all weights equal to zero");
                    }

                    // Check for negative weights
                    if (row.Any(w => w < 0))
                    {
                        validate.AddError("CascadeGrowthConfig", $"GrowthMatrix[{i}] contains negative weights");
                    }

                    // Validation Rule 9: Check for invalid height decrease transitions
                    // Cascade growth should only allow growth or staying the same, never shrinking
                    int currentHeight = data.MinHeight + i;
                    bool hasValidTransition = false;
                    for (int colIndex = 0; colIndex < row.Length; colIndex++)
                    {
                        int targetHeight = data.MinHeight + colIndex;
                        // Valid transitions are those where targetHeight >= currentHeight
                        if (row[colIndex] > 0 && targetHeight >= currentHeight)
                        {
                            hasValidTransition = true;
                            break;
                        }
                    }
                    
                    if (!hasValidTransition)
                    {
                        validate.AddError("CascadeGrowthConfig", 
                            $"GrowthMatrix[{i}] (height {currentHeight}) has no valid transitions that allow growth or staying the same. " +
                            $"All positive weights are for heights less than {currentHeight}, which would cause invalid height decrease. " +
                            $"Cascade growth cannot decrease height (e.g., {currentHeight} -> {currentHeight - 1} is invalid).");
                    }
                }
            }
        }
    }
}

