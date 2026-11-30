using BlipsAndBlops.ArtPipeline.Models;

namespace BlipsAndBlops.ArtPipeline.Tests.models;

public sealed class ArtStatusNamesTests
{
    [Theory]
    [InlineData(ArtStatus.Placeholder, "Placeholder")]
    [InlineData(ArtStatus.AiGenerated, "AI generated")]
    [InlineData(ArtStatus.Release, "Release")]
    public void DisplayName_NamesEachStatus(ArtStatus status, string name) =>
        Assert.Equal(name, ArtStatusNames.DisplayName(status));
}
