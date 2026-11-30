using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotArgsTests
{
    [Fact]
    public void Without_arguments_nothing_is_captured()
    {
        var args = ShotArgs.Parse([]);

        Assert.False(args.Batch);
        Assert.False(args.Quit);
    }

    [Fact]
    public void Capture_all_captures_every_shot_and_quits()
    {
        var args = ShotArgs.Parse(["--capture-all"]);

        Assert.True(args.Batch);
        Assert.True(args.Quit);
        Assert.True(args.Captures("anything"));
    }

    [Fact]
    public void Named_shots_capture_only_those()
    {
        var args = ShotArgs.Parse(["--shot=LowSide", "--shot=orbit", "--unknown"]);

        Assert.True(args.Batch);
        Assert.True(args.Captures("lowside"));
        Assert.True(args.Captures("Orbit"));
        Assert.False(args.Captures("Chase"));
    }

    [Fact]
    public void Stay_keeps_the_scene_open_after_the_batch()
    {
        var args = ShotArgs.Parse(["--capture-all", "--stay"]);

        Assert.True(args.Batch);
        Assert.False(args.Quit);
    }
}
