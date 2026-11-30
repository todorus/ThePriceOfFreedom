using InteractiveFiction.Music.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.music.models;

public sealed class LocationMusicTagsTests
{
    [Fact]
    public void Read_GivesTheTrack()
    {
        Assert.Equal(new LocationMusicTagReading(new PlayTrack("garage"), []), LocationMusicTags.Read(["bgm_garage"]));
    }

    [Fact]
    public void Read_GivesNothing_WithoutABgmTag()
    {
        Assert.Equal(new LocationMusicTagReading(null, []), LocationMusicTags.Read(["bark: bye", "mood: calm"]));
    }

    [Fact]
    public void Read_IgnoresOtherTags()
    {
        var reading = LocationMusicTags.Read(["bark: red_you_there", "bgm_kinashi_tower"]);

        Assert.Equal(new PlayTrack("kinashi_tower"), reading.Cue);
        Assert.Empty(reading.Warnings);
    }

    [Theory]
    [InlineData("BGM_garage", "garage")]
    [InlineData("  bgm_garage  ", "garage")]
    [InlineData("bgm_ High_Garden ", "High_Garden")]
    public void Read_MatchesThePrefixInAnyCapitalisation_AndTrims(string tag, string id)
    {
        Assert.Equal(new PlayTrack(id), LocationMusicTags.Read([tag]).Cue);
    }

    [Theory]
    [InlineData("bgm_stop")]
    [InlineData("bgm_STOP")]
    [InlineData("BGM_Stop ")]
    public void Read_GivesAStop_ForTheStopKeyword(string tag)
    {
        Assert.Equal(new LocationMusicTagReading(new StopTrack(), []), LocationMusicTags.Read([tag]));
    }

    [Fact]
    public void Read_UsesTheFirstOfSeveral_AndWarns()
    {
        var reading = LocationMusicTags.Read(["bgm_garage", "bgm_stop"]);

        Assert.Equal(new PlayTrack("garage"), reading.Cue);
        var warning = Assert.Single(reading.Warnings);
        Assert.Contains("bgm_stop", warning);
    }

    [Fact]
    public void Read_SkipsATagWithoutAnId_AndWarns()
    {
        var reading = LocationMusicTags.Read(["bgm_", "bgm_garage"]);

        Assert.Equal(new PlayTrack("garage"), reading.Cue);
        Assert.Single(reading.Warnings);
    }

    [Fact]
    public void Read_GivesNothing_ForOnlyATagWithoutAnId()
    {
        var reading = LocationMusicTags.Read(["bgm_  "]);

        Assert.Null(reading.Cue);
        Assert.Single(reading.Warnings);
    }

    [Fact]
    public void Read_DoesNotTakeAWordThatOnlyStartsLikeTheTag()
    {
        Assert.Null(LocationMusicTags.Read(["bgm: garage", "bgmgarage"]).Cue);
    }

    [Fact]
    public void Read_ReadsTheTagsOfARealStory()
    {
        var reads = Runtime("""
            #bgm_garage
            #bark: hello
            Hi.
            Plain.
            Bye. #bgm_stop
            """).ReadAll(new InteractiveFiction.World.Models.GameWorld());

        Assert.Equal(new PlayTrack("garage"), LocationMusicTags.Read(reads[0].Tags).Cue);
        Assert.Null(LocationMusicTags.Read(reads[1].Tags).Cue);
        Assert.Equal(new StopTrack(), LocationMusicTags.Read(reads[2].Tags).Cue);
    }

    [Fact]
    public void Find_GivesTheRegisteredId_InAnyCapitalisation()
    {
        Assert.Equal("garage", LocationMusicTags.Find(" GARAGE ", ["garage", "high_garden"]));
    }

    [Fact]
    public void Find_PrefersAnExactMatch()
    {
        Assert.Equal("Garage", LocationMusicTags.Find("Garage", ["garage", "Garage"]));
    }

    [Fact]
    public void Find_GivesNothing_ForAnUnknownId_AnEmptyId_OrTheStopKeyword()
    {
        Assert.Null(LocationMusicTags.Find("yamamoto", ["garage"]));
        Assert.Null(LocationMusicTags.Find(" ", ["garage"]));
        Assert.Null(LocationMusicTags.Find("stop", ["garage", "stop"]));
    }
}
