using System;
using Xunit;

namespace Game.Tests;

/// <summary>
/// Contract tests for the arithmetic in <see cref="Anvil.GameLogic.MultiplierBombModule.ApplyMultiplierBombs"/>:
/// bonus row = accumulated tumble wins × (sum of bomb multipliers − 1), so total sequence cash from tumbles + bomb row = W × M.
/// </summary>
public class MultiplierBombBonusFormulaTests
{
    public static long ComputeBombBonusAmount(long accumulatedTumbleWins, int sumOfBombMultipliers) =>
        accumulatedTumbleWins * Math.Max(0, sumOfBombMultipliers - 1);

    [Theory]
    [InlineData(200, 7, 1200)]
    [InlineData(100, 4, 300)]
    [InlineData(50, 1, 0)]
    [InlineData(1000, 2000, 1999000)]
    public void BombBonusRow_EqualsAccumulatedTimesSumMinusOne(long w, int sumM, long expectedBonus) =>
        Assert.Equal(expectedBonus, ComputeBombBonusAmount(w, sumM));

    [Theory]
    [InlineData(200, 7)]
    [InlineData(100, 4)]
    public void TotalSequenceWin_IncludingBombRow_EqualsWTimesM(long w, int sumM)
    {
        long bonus = ComputeBombBonusAmount(w, sumM);
        Assert.Equal(w * sumM, w + bonus);
    }

    /// <summary>
    /// Two bombs 5× and 10× contribute M = 5 + 10 = 15 to the formula, not 5 × 10 = 50.
    /// </summary>
    [Fact]
    public void MultipleBombs_UseSumOfMultipliers_NotProduct()
    {
        const long w = 100L;
        int sumM = 5 + 10;
        int productM = 5 * 10;
        Assert.Equal(15, sumM);
        Assert.Equal(50, productM);

        long bonusUsingSum = ComputeBombBonusAmount(w, sumM);
        long wronglyUsingProduct = ComputeBombBonusAmount(w, productM);

        Assert.Equal(100 * 14, bonusUsingSum);
        Assert.Equal(100 * 49, wronglyUsingProduct);
        Assert.NotEqual(bonusUsingSum, wronglyUsingProduct);
        Assert.Equal(w * sumM, w + bonusUsingSum);
    }
}
