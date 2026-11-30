using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class DriveSeedTests
{
    private static readonly DriveSeedPart[] Parts = Enum.GetValues<DriveSeedPart>();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-7)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void A_seed_always_gives_every_part_the_same_seed_and_never_a_negative_one(int seed)
    {
        foreach (var part in Parts)
        {
            Assert.Equal(DriveSeed.For(seed, part), DriveSeed.For(seed, part));
            Assert.True(DriveSeed.For(seed, part) >= 0);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12345)]
    public void The_parts_of_a_drive_never_share_a_seed(int seed)
    {
        var seeds = Parts.Select(part => DriveSeed.For(seed, part)).ToArray();

        Assert.Equal(seeds.Length, seeds.Distinct().Count());
    }

    [Fact]
    public void Different_drives_give_a_part_different_seeds()
    {
        foreach (var part in Parts)
        {
            var seeds = Enumerable.Range(0, 100).Select(seed => DriveSeed.For(seed, part)).ToArray();
            Assert.Equal(seeds.Length, seeds.Distinct().Count());
        }
    }
}
