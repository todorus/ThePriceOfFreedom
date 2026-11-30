using InteractiveFiction.Menu.Models;

namespace InteractiveFiction.Domain.Tests.menu.models;

public sealed class BuildNumberTests
{
    [Fact]
    public void The_label_names_the_build()
    {
        Assert.Equal("Build 20261123.1", BuildNumber.FromVersion("20261123.1").Label);
    }

    [Fact]
    public void The_version_is_trimmed()
    {
        var build = BuildNumber.FromVersion("  20261123.1\n");

        Assert.Equal("20261123.1", build.Version);
        Assert.Equal("Build 20261123.1", build.Label);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_project_without_a_number_shows_nothing(string? version)
    {
        var build = BuildNumber.FromVersion(version);

        Assert.Equal(string.Empty, build.Version);
        Assert.Equal(string.Empty, build.Label);
    }
}
