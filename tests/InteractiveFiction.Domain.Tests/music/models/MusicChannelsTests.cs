using InteractiveFiction.Music.Models;

namespace InteractiveFiction.Domain.Tests.music.models;

public sealed class MusicChannelsTests
{
    private const string Background = MusicChannels.Background;
    private const string Location = MusicChannels.Location;

    [Fact]
    public void Play_FadesTheClipIn_OnANewChannel()
    {
        var (next, change) = MusicChannels.Silent.Play(Background, "menu");

        Assert.Equal("menu", next.On(Background));
        Assert.Equal(new MusicChange(Background, null, "menu"), change);
    }

    [Fact]
    public void Play_CrossfadesFromTheClipPlaying_OnTheSameChannel()
    {
        var (playing, _) = MusicChannels.Silent.Play(Background, "map");

        var (next, change) = playing.Play(Background, "credits");

        Assert.Equal("credits", next.On(Background));
        Assert.Equal(new MusicChange(Background, "map", "credits"), change);
    }

    [Fact]
    public void Play_ChangesNothing_ForTheClipPlaying()
    {
        var (playing, _) = MusicChannels.Silent.Play(Background, "map");

        var (next, change) = playing.Play(Background, "map");

        Assert.Same(playing, next);
        Assert.True(change.IsNone);
    }

    [Fact]
    public void Channels_PlayOverEachOther()
    {
        var (map, _) = MusicChannels.Silent.Play(Background, "map");

        var (next, change) = map.Play(Location, "garage");

        Assert.Equal("map", next.On(Background));
        Assert.Equal("garage", next.On(Location));
        Assert.Equal(new MusicChange(Location, null, "garage"), change);
    }

    [Fact]
    public void TheSameClip_OnAnotherChannel_FadesIn()
    {
        var (map, _) = MusicChannels.Silent.Play(Background, "theme");

        Assert.Equal(new MusicChange(Location, null, "theme"), map.Play(Location, "theme").Change);
    }

    [Fact]
    public void Stop_FadesOutTheChannel_AndLeavesTheOthers()
    {
        var both = MusicChannels.Silent.Play(Background, "map").Next.Play(Location, "garage").Next;

        var (next, change) = both.Stop(Location);

        Assert.Null(next.On(Location));
        Assert.Equal("map", next.On(Background));
        Assert.Equal(new MusicChange(Location, "garage", null), change);
    }

    [Fact]
    public void Stop_ChangesNothing_OnASilentOrUnknownChannel()
    {
        var (next, change) = MusicChannels.Silent.Stop("nowhere");

        Assert.Same(MusicChannels.Silent, next);
        Assert.True(change.IsNone);
    }

    [Fact]
    public void Play_AfterStop_FadesTheSameClipInAgain()
    {
        var stopped = MusicChannels.Silent.Play(Location, "garage").Next.Stop(Location).Next;

        Assert.Equal(new MusicChange(Location, null, "garage"), stopped.Play(Location, "garage").Change);
    }

    [Fact]
    public void Channels_MatchInAnyCapitalisation_AndAreTrimmed()
    {
        var (playing, _) = MusicChannels.Silent.Play(" Background ", "map");

        Assert.Equal("map", playing.On("BACKGROUND"));
        Assert.True(playing.Play("background", " map ").Change.IsNone);
    }

    [Fact]
    public void Clips_MatchExactly()
    {
        var (playing, _) = MusicChannels.Silent.Play(Background, "map");

        Assert.Equal(new MusicChange(Background, "map", "Map"), playing.Play(Background, "Map").Change);
    }

    [Theory]
    [InlineData("", "map")]
    [InlineData("  ", "map")]
    [InlineData("background", "")]
    public void Play_Throws_ForAnEmptyChannelOrClip(string channel, string clip)
    {
        Assert.Throws<ArgumentException>(() => MusicChannels.Silent.Play(channel, clip));
    }

    [Fact]
    public void Play_Throws_ForNull()
    {
        Assert.Throws<ArgumentNullException>(() => MusicChannels.Silent.Play(null!, "map"));
        Assert.Throws<ArgumentNullException>(() => MusicChannels.Silent.Play(Background, null!));
        Assert.Throws<ArgumentNullException>(() => MusicChannels.Silent.Stop(null!));
    }

    [Fact]
    public void Playing_IsUnchanged_ByAStep()
    {
        var (playing, _) = MusicChannels.Silent.Play(Background, "map");

        playing.Play(Background, "credits");
        playing.Stop(Background);

        Assert.Equal("map", playing.On(Background));
        Assert.Null(MusicChannels.Silent.On(Background));
    }
}
