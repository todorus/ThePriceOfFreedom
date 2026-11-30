using InteractiveFiction.Gameplay.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.gameplay.models;

public sealed class GameplayWorldExtensionsTests
{
    [Fact]
    public void Gameplay_WithoutSettings_IsTheDefault_WhereStoriesAloneMoveCharacters()
    {
        var settings = EmptyWorld().Gameplay();

        Assert.Equal(GameplaySettings.Default, settings);
        Assert.False(settings.CharactersFollowSchedules);
    }

    [Fact]
    public void Gameplay_IsTheSettingsTheWorldHolds()
    {
        var settings = new GameplaySettings(GameplaySettings.TheId, CharactersFollowSchedules: true);

        Assert.Equal(settings, EmptyWorld().Set(settings).Gameplay());
    }

    [Fact]
    public void Gameplay_IgnoresSettingsUnderAnotherId()
    {
        var other = new GameplaySettings(new GameplaySettingsId("other"), CharactersFollowSchedules: true);

        Assert.Equal(GameplaySettings.Default, EmptyWorld().Set(other).Gameplay());
    }

    [Fact]
    public void Gameplay_InAWorldWithoutSettings_Throws()
    {
        var world = new GameWorld(typeof(Location));

        Assert.Throws<UnsupportedWorldTypeException>(() => world.Gameplay());
    }
}
