using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class BarkVariationsTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void Pick_CountsTheVariationFromOne(int variation, int index)
    {
        Assert.Equal(index, BarkVariations.Pick(3, variation, new Random(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Pick_ClampsAVariationBeforeTheFirst_ToTheFirst(int variation)
    {
        Assert.Equal(0, BarkVariations.Pick(3, variation, new Random(1)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(9)]
    [InlineData(int.MaxValue)]
    public void Pick_ClampsAVariationPastTheLast_ToTheLast(int variation)
    {
        Assert.Equal(2, BarkVariations.Pick(3, variation, new Random(1)));
    }

    [Fact]
    public void Pick_WithoutAVariation_PicksEveryOneAtRandom_AndOnlyThose()
    {
        var random = new Random(7);
        var picked = Enumerable.Range(0, 300).Select(_ => BarkVariations.Pick(3, null, random)).ToHashSet();

        Assert.Equal([0, 1, 2], picked.Order());
    }

    [Fact]
    public void Pick_WithoutAVariation_IsTheSameForTheSameSeed()
    {
        int[] Picks(int seed)
        {
            var random = new Random(seed);
            return Enumerable.Range(0, 20).Select(_ => BarkVariations.Pick(4, null, random)).ToArray();
        }

        Assert.Equal(Picks(42), Picks(42));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(5)]
    public void Pick_OfASingleVariation_IsIt(int? variation)
    {
        Assert.Equal(0, BarkVariations.Pick(1, variation, new Random(1)));
    }

    [Fact]
    public void Pick_RejectsABarkWithoutVariations()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BarkVariations.Pick(0, null, new Random(1)));
    }
}
