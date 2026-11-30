using InteractiveFiction.Controls.Models;

namespace InteractiveFiction.Domain.Tests.controls.models;

public sealed class InputSchemeTrackerTests
{
    [Fact]
    public void It_knows_no_scheme_before_any_input()
    {
        Assert.Equal(InputScheme.Unknown, new InputSchemeTracker().Latest);
    }

    [Theory]
    [InlineData(InputScheme.KeyboardMouse)]
    [InlineData(InputScheme.Controller)]
    public void The_first_input_changes_the_scheme(InputScheme scheme)
    {
        var (next, changed) = new InputSchemeTracker().Observe(scheme);

        Assert.True(changed);
        Assert.Equal(scheme, next.Latest);
    }

    [Fact]
    public void The_same_scheme_again_is_no_change()
    {
        var (tracker, _) = new InputSchemeTracker().Observe(InputScheme.KeyboardMouse);

        var (next, changed) = tracker.Observe(InputScheme.KeyboardMouse);

        Assert.False(changed);
        Assert.Equal(InputScheme.KeyboardMouse, next.Latest);
    }

    [Fact]
    public void Switching_back_and_forth_is_a_change_every_time()
    {
        var tracker = new InputSchemeTracker();
        foreach (var scheme in new[] { InputScheme.KeyboardMouse, InputScheme.Controller, InputScheme.KeyboardMouse })
        {
            (tracker, var changed) = tracker.Observe(scheme);
            Assert.True(changed);
            Assert.Equal(scheme, tracker.Latest);
        }
    }

    [Theory]
    [InlineData(InputScheme.Unknown)]
    [InlineData(InputScheme.Controller)]
    public void Unknown_input_changes_nothing(InputScheme before)
    {
        var tracker = new InputSchemeTracker(before);

        var (next, changed) = tracker.Observe(InputScheme.Unknown);

        Assert.False(changed);
        Assert.Equal(before, next.Latest);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.2f, false)]
    [InlineData(0.49f, false)]
    [InlineData(-0.49f, false)]
    [InlineData(0.5f, true)]
    [InlineData(-0.5f, true)]
    [InlineData(1f, true)]
    [InlineData(-1f, true)]
    public void Only_a_deliberate_push_of_a_stick_or_trigger_counts(float value, bool deliberate)
    {
        Assert.Equal(deliberate, InputSchemeTracker.IsDeliberateAxis(value));
    }
}
