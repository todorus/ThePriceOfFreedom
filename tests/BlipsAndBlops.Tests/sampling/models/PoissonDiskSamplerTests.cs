using System.Numerics;
using BlipsAndBlops.Sampling;

namespace BlipsAndBlops.Tests.sampling.models;

public sealed class PoissonDiskSamplerTests
{
    private static readonly Vector2 Min = Vector2.Zero;
    private static readonly Vector2 Max = new(10, 10);

    private static IReadOnlyList<PoissonDisk> Sample(int seed, Func<Vector2, float>? radiusAt = null, Func<Vector2, bool>? accept = null) =>
        PoissonDiskSampler.Sample(Min, Max, 0.2f, 0.6f, radiusAt ?? (_ => 0.3f), accept, new Random(seed));

    [Fact]
    public void Sample_WithTheSameSeed_GivesTheSameDisks()
    {
        Assert.Equal(Sample(7), Sample(7));
        Assert.NotEqual(Sample(7), Sample(8));
    }

    [Fact]
    public void Sample_NeverOverlapsTwoDisks()
    {
        var disks = Sample(1, point => 0.2f + 0.4f * point.X / 10);

        for (var i = 0; i < disks.Count; i++)
        for (var j = i + 1; j < disks.Count; j++)
            Assert.True(
                Vector2.Distance(disks[i].Position, disks[j].Position) >= disks[i].Radius + disks[j].Radius - 1e-4f,
                $"Disks {i} and {j} overlap.");
    }

    [Fact]
    public void Sample_KeepsEveryDiskInTheRectangle_AndClampsItsRadius()
    {
        var disks = Sample(2, _ => 5f);

        Assert.NotEmpty(disks);
        Assert.All(disks, disk =>
        {
            Assert.InRange(disk.Position.X, Min.X, Max.X);
            Assert.InRange(disk.Position.Y, Min.Y, Max.Y);
            Assert.Equal(0.6f, disk.Radius);
        });
    }

    [Fact]
    public void Sample_LeavesRejectedPointsEmpty_AndFillsBothSidesOfAGap()
    {
        var disks = Sample(3, accept: point => MathF.Abs(point.X - 5) > 1);

        Assert.DoesNotContain(disks, disk => MathF.Abs(disk.Position.X - 5) <= 1);
        Assert.Contains(disks, disk => disk.Position.X < 4);
        Assert.Contains(disks, disk => disk.Position.X > 6);
    }

    [Fact]
    public void Sample_PacksTheAreaDensely()
    {
        var disks = Sample(4);

        // Random close packing of equal disks covers about 55% of the plane; Bridson gets close to it.
        var covered = disks.Sum(disk => MathF.PI * disk.Radius * disk.Radius) / (Max.X * Max.Y);
        Assert.InRange(covered, 0.4f, 0.8f);
    }

    [Fact]
    public void Sample_SmallerRadii_GiveMoreDisks()
    {
        var small = PoissonDiskSampler.Sample(Min, Max, 0.1f, 0.6f, _ => 0.1f, null, new Random(5));
        var large = PoissonDiskSampler.Sample(Min, Max, 0.1f, 0.6f, _ => 0.5f, null, new Random(5));

        Assert.True(small.Count > 10 * large.Count);
    }

    [Fact]
    public void Sample_WithMoreSeedAttempts_StartsInNarrowStripsItWouldOtherwiseMiss()
    {
        // Thin strips across the rectangle, far narrower than a coarse cell: a single seed per cell mostly misses.
        static bool Strip(Vector2 point) => point.Y % 2.4f is > 1.0f and < 1.4f;
        var once = 0;
        var often = 0;
        for (var seed = 0; seed < 10; seed++)
        {
            once += PoissonDiskSampler.Sample(Min, Max, 0.1f, 0.3f, _ => 0.1f, Strip, new Random(seed), attempts: 1).Count;
            often += PoissonDiskSampler.Sample(Min, Max, 0.1f, 0.3f, _ => 0.1f, Strip, new Random(seed), attempts: 1, seedAttempts: 30).Count;
        }

        Assert.True(often > once * 1.5f, $"{often} disks with more seed attempts, {once} with one");
    }

    [Fact]
    public void Sample_WithOneSeedAttempt_IsUnchanged()
    {
        Assert.Equal(
            PoissonDiskSampler.Sample(Min, Max, 0.2f, 0.6f, _ => 0.3f, null, new Random(7)),
            PoissonDiskSampler.Sample(Min, Max, 0.2f, 0.6f, _ => 0.3f, null, new Random(7), seedAttempts: 1));
    }
}
