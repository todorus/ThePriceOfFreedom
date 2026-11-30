using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class RevealPaceTests
{
    private static readonly TextOptions Text = new(100f, 400f);

    [Fact]
    public void It_starts_at_the_default_reading_speed()
    {
        var pace = RevealPace.Normal;

        Assert.Equal(PaceMode.Normal, pace.Mode);
        Assert.Equal(TextOptions.DefaultRevealSpeed, pace.Speed);
        Assert.Equal(1f, pace.TimeScale);
        Assert.False(pace.Instant);
        Assert.False(pace.AutoPick);
        Assert.False(pace.HoldsFocus);
    }

    [Fact]
    public void It_reads_at_the_options_reveal_speed()
    {
        Assert.Equal(100f, RevealPace.Normal.WithText(Text).Speed);
    }

    [Fact]
    public void Text_options_are_brought_within_bounds()
    {
        var pace = RevealPace.Normal.WithText(new TextOptions(0f, float.NaN));

        Assert.Equal(TextOptions.MinSpeed, pace.Speed);
        Assert.Equal(TextOptions.DefaultFastForwardSpeed, pace.Text.FastForwardSpeed);
    }

    [Fact]
    public void Holding_fast_forwards_with_shorter_pauses_and_holds_the_focus()
    {
        var pace = RevealPace.Normal.WithText(Text).Hold(true);

        Assert.Equal(PaceMode.FastForward, pace.Mode);
        Assert.Equal(400f, pace.Speed);
        Assert.Equal(0.25f, pace.TimeScale);
        Assert.True(pace.HoldsFocus);
        Assert.False(pace.Instant);
        Assert.False(pace.AutoPick);
    }

    [Fact]
    public void Letting_go_goes_back_to_the_reading_speed()
    {
        var pace = RevealPace.Normal.WithText(Text).Hold(true).Hold(false);

        Assert.Equal(PaceMode.Normal, pace.Mode);
        Assert.Equal(100f, pace.Speed);
        Assert.False(pace.HoldsFocus);
    }

    [Fact]
    public void A_skip_shows_everything_at_once_and_picks_the_first_choice()
    {
        var pace = RevealPace.Normal.StartSkip();

        Assert.Equal(PaceMode.Skip, pace.Mode);
        Assert.True(pace.Instant);
        Assert.True(pace.AutoPick);
        Assert.Equal(0f, pace.TimeScale);
        Assert.False(pace.HoldsFocus);
    }

    [Fact]
    public void A_skip_outranks_the_hold_and_survives_letting_go()
    {
        var pace = RevealPace.Normal.Hold(true).StartSkip().Hold(false);

        Assert.Equal(PaceMode.Skip, pace.Mode);
    }

    [Fact]
    public void Once_the_skip_is_over_the_pace_follows_the_advance_as_it_is_held()
    {
        Assert.Equal(PaceMode.Normal, RevealPace.Normal.StartSkip().StopSkip().Mode);
        Assert.Equal(PaceMode.FastForward, RevealPace.Normal.StartSkip().Hold(true).StopSkip().Mode);
    }

    [Fact]
    public void Changing_the_options_keeps_the_mode()
    {
        var pace = RevealPace.Normal.Hold(true).WithText(Text);

        Assert.Equal(PaceMode.FastForward, pace.Mode);
        Assert.Equal(400f, pace.Speed);
    }
}
