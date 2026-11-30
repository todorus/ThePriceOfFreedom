using BlipsAndBlops.ArtPipeline.Models;

namespace BlipsAndBlops.ArtPipeline.Tests.models;

public sealed class ArtStatusSummaryTests
{
    [Fact]
    public void Shared_IsTheStatusAllHave() =>
        Assert.Equal(ArtStatus.Release, ArtStatusSummary.Shared([ArtStatus.Release, ArtStatus.Release, ArtStatus.Release]));

    [Fact]
    public void Shared_IsTheOnlyStatusOfASingleAsset() =>
        Assert.Equal(ArtStatus.Placeholder, ArtStatusSummary.Shared([ArtStatus.Placeholder]));

    [Fact]
    public void Shared_IsNullWhenTheyDiffer() =>
        Assert.Null(ArtStatusSummary.Shared([ArtStatus.Release, ArtStatus.Release, ArtStatus.AiGenerated]));

    [Fact]
    public void Shared_IsNullForNone() => Assert.Null(ArtStatusSummary.Shared([]));

    [Fact]
    public void Count_CountsEachStatusInOrderIncludingAbsentOnes() =>
        Assert.Equal(
            [
                new KeyValuePair<ArtStatus, int>(ArtStatus.Placeholder, 0),
                new KeyValuePair<ArtStatus, int>(ArtStatus.AiGenerated, 1),
                new KeyValuePair<ArtStatus, int>(ArtStatus.Release, 2),
            ],
            ArtStatusSummary.Count([ArtStatus.Release, ArtStatus.AiGenerated, ArtStatus.Release]));

    [Fact]
    public void Count_IsAllZeroForNone() =>
        Assert.All(ArtStatusSummary.Count([]), count => Assert.Equal(0, count.Value));
}
