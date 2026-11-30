using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class AdvancePressTests
{
    [Fact]
    public void A_press_hurries_at_once()
    {
        var (press, signal) = AdvancePress.Released.Press(10.0);

        Assert.Equal(AdvanceSignal.Hurry, signal);
        Assert.Equal(10.0, press.PressedAt);
        Assert.False(press.Holding);
    }

    [Fact]
    public void A_tap_never_fast_forwards()
    {
        var (press, _) = AdvancePress.Released.Press(10.0);
        (press, var ticked) = press.Tick(10.1);
        var (released, signal) = press.Release();

        Assert.Equal(AdvanceSignal.None, ticked);
        Assert.Equal(AdvanceSignal.None, signal);
        Assert.Null(released.PressedAt);
    }

    [Fact]
    public void A_press_held_for_the_delay_fast_forwards_once()
    {
        var (press, _) = AdvancePress.Released.Press(10.0);

        (press, var held) = press.Tick(10.0 + AdvancePress.DefaultHoldDelay);
        (press, var again) = press.Tick(12.0);

        Assert.Equal(AdvanceSignal.FastForwardStarted, held);
        Assert.Equal(AdvanceSignal.None, again);
        Assert.True(press.Holding);
    }

    [Fact]
    public void Letting_go_of_a_hold_stops_fast_forwarding()
    {
        var (press, _) = AdvancePress.Released.Press(0.0);
        (press, _) = press.Tick(1.0);

        var (released, signal) = press.Release();

        Assert.Equal(AdvanceSignal.FastForwardStopped, signal);
        Assert.False(released.Holding);
        Assert.Null(released.PressedAt);
    }

    [Fact]
    public void A_second_press_while_one_is_down_is_not_a_new_one()
    {
        var (press, _) = AdvancePress.Released.Press(0.0);

        var (again, signal) = press.Press(0.2);

        Assert.Equal(AdvanceSignal.None, signal);
        Assert.Equal(0.0, again.PressedAt);
    }

    [Fact]
    public void Nothing_is_held_without_a_press()
    {
        var (press, ticked) = AdvancePress.Released.Tick(100.0);
        var (_, released) = press.Release();

        Assert.Equal(AdvanceSignal.None, ticked);
        Assert.Equal(AdvanceSignal.None, released);
    }

    [Fact]
    public void The_hold_delay_can_be_tuned()
    {
        var (press, _) = (AdvancePress.Released with { HoldDelay = 1.0 }).Press(0.0);

        Assert.Equal(AdvanceSignal.None, press.Tick(0.5).Signal);
        Assert.Equal(AdvanceSignal.FastForwardStarted, press.Tick(1.0).Signal);
    }

    [Fact]
    public void A_new_press_after_a_release_hurries_again()
    {
        var (press, _) = AdvancePress.Released.Press(0.0);
        (press, _) = press.Release();

        Assert.Equal(AdvanceSignal.Hurry, press.Press(5.0).Signal);
    }
}
