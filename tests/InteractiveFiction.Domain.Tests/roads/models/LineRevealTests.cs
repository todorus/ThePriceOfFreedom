using System.Numerics;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Domain.Tests.roads.models;

public sealed class LineRevealTests
{
    /// <summary>Two lines in a row: 2 long along X, then 2 long along Z.</summary>
    private static readonly Vector3[] Corner =
    [
        new(0, 0, 0), new(2, 0, 0),
        new(2, 0, 0), new(2, 0, 2),
    ];

    [Fact]
    public void Nothing_ShowsNothing() =>
        Assert.Empty(LineReveal.Revealed(Corner, 0f));

    [Fact]
    public void All_ShowsEveryLine() =>
        Assert.Equal(Corner, LineReveal.Revealed(Corner, 1f));

    [Fact]
    public void FractionsOutsideTheLine_AreClamped()
    {
        Assert.Equal(Corner, LineReveal.Revealed(Corner, 1.5f));
        Assert.Empty(LineReveal.Revealed(Corner, -0.5f));
    }

    [Fact]
    public void PartWayThroughALine_CutsItThere() =>
        Assert.Equal(
            [new(0, 0, 0), new(2, 0, 0), new(2, 0, 0), new(2, 0, 1)],
            LineReveal.Revealed(Corner, 0.75f));

    [Fact]
    public void WithinTheFirstLine_ShowsOnlyPartOfIt() =>
        Assert.Equal([new(0, 0, 0), new(1, 0, 0)], LineReveal.Revealed(Corner, 0.25f));

    [Fact]
    public void AtTheEndOfALine_ShowsItWholeAndNoneOfTheNext() =>
        Assert.Equal([new(0, 0, 0), new(2, 0, 0)], LineReveal.Revealed(Corner, 0.5f));

    [Fact]
    public void ALineWithoutLength_ShowsWholeOnceStarted()
    {
        Vector3[] point = [new(1, 0, 1), new(1, 0, 1)];

        Assert.Equal(point, LineReveal.Revealed(point, 0.1f));
        Assert.Empty(LineReveal.Revealed(point, 0f));
    }

    [Fact]
    public void ATrailingOddPoint_IsIgnored() =>
        Assert.Equal(Corner, LineReveal.Revealed([.. Corner, new Vector3(5, 0, 5)], 1f));
}
