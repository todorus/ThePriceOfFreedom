using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotMoveTests
{
    [Theory]
    [InlineData(ShotEase.Linear)]
    [InlineData(ShotEase.InOut)]
    [InlineData(ShotEase.In)]
    [InlineData(ShotEase.Out)]
    public void A_move_runs_from_its_start_to_its_end(ShotEase ease)
    {
        Assert.Equal(0, ShotMove.Progress(0, 48, ease));
        Assert.Equal(1, ShotMove.Progress(47, 48, ease), 0.0001f);
        for (var frame = 1; frame < 48; frame++)
            Assert.True(ShotMove.Progress(frame, 48, ease) >= ShotMove.Progress(frame - 1, 48, ease));
    }

    [Fact]
    public void The_easings_shape_the_pace()
    {
        Assert.Equal(0.5f, ShotMove.Progress(2, 5, ShotEase.Linear));
        Assert.Equal(0.5f, ShotMove.Progress(2, 5, ShotEase.InOut));
        Assert.Equal(0.25f, ShotMove.Progress(2, 5, ShotEase.In));
        Assert.Equal(0.75f, ShotMove.Progress(2, 5, ShotEase.Out));
    }

    [Fact]
    public void A_still_is_at_its_start()
    {
        Assert.Equal(0, ShotMove.Progress(0, 1, ShotEase.InOut));
    }

    [Fact]
    public void A_still_is_one_file_and_a_move_a_numbered_folder()
    {
        Assert.Equal("LowSide.png", ShotMove.FileName("LowSide", 0, 1));
        Assert.Equal("Orbit/Orbit_0007.png", ShotMove.FileName("Orbit", 7, 48));
    }

    [Theory]
    [InlineData("Low side", "Low_side")]
    [InlineData("../up", "_up")]
    [InlineData("", "shot")]
    [InlineData("...", "shot")]
    public void Names_are_safe_to_save(string name, string safe)
    {
        Assert.Equal(safe, ShotMove.SafeName(name));
    }
}
