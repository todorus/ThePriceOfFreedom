using System.Collections.Immutable;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class SuspensionHoldTests
{
    private static readonly SuspendedStory Story = new("story", 3, "{state}");

    private static readonly SuspendedStory Awaiting =
        Story with { Awaiting = ImmutableHashSet.Create("mission_deadline_met") };

    private static ImmutableDictionary<string, object> Met(bool value = true) =>
        ImmutableDictionary<string, object>.Empty.Add("mission_deadline_met", value);

    /// <summary>Checks <paramref name="actual"/> is <see cref="Story"/>, awaiting nothing, with <paramref name="variables"/>.</summary>
    private static void AssertGoesOnWith(SuspendedStory? actual, ImmutableDictionary<string, object> variables)
    {
        Assert.NotNull(actual);
        Assert.Equal((Story.Id, Story.Turn, Story.State), (actual.Id, actual.Turn, actual.State));
        Assert.Empty(actual.Awaiting);
        Assert.Equal(variables.OrderBy(pair => pair.Key), actual.Variables.OrderBy(pair => pair.Key));
    }

    [Fact]
    public void A_request_with_nothing_held_is_answered_at_once_without_a_story()
    {
        var (hold, answers) = SuspensionHold.Empty.Request("a");

        Assert.Equal([new SuspensionAnswer("a", null)], answers);
        Assert.Equal(SuspensionHold.Empty, hold);
    }

    [Fact]
    public void A_story_that_awaits_nothing_is_handed_out_with_the_next_request_and_only_once()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Story);

        var (hold, answers) = held.Request("a");
        var (_, again) = hold.Request("b");

        Assert.Equal([new SuspensionAnswer("a", Story)], answers);
        Assert.Equal([new SuspensionAnswer("b", null)], again);
    }

    [Fact]
    public void A_request_waits_while_the_story_awaits_variables_and_is_answered_once_they_are_set()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);

        var (waiting, early) = held.Request("a");
        var (hold, result, answers) = waiting.Set(Met());

        Assert.Empty(early);
        Assert.True(waiting.Waiting);
        Assert.Equal(["a"], waiting.Parked);
        Assert.Equal(new SuspensionVariablesResult.Accepted("story"), result);
        var answer = Assert.Single(answers);
        Assert.Equal("a", answer.RequestId);
        AssertGoesOnWith(answer.Suspended, Met());
        Assert.Equal(SuspensionHold.Empty, hold);
    }

    [Fact]
    public void Variables_set_before_the_request_go_with_the_story_when_it_comes()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);

        var (set, result, early) = held.Set(Met(false));
        var (_, answers) = set.Request("a");

        Assert.IsType<SuspensionVariablesResult.Accepted>(result);
        Assert.Empty(early);
        Assert.False(set.Waiting);
        var answer = Assert.Single(answers);
        Assert.Equal("a", answer.RequestId);
        AssertGoesOnWith(answer.Suspended, Met(false));
    }

    [Fact]
    public void A_story_awaiting_several_variables_waits_for_the_last()
    {
        var story = Story with { Awaiting = ImmutableHashSet.Create("a", "b") };
        var (held, _, _) = SuspensionHold.Empty.Hold(story);
        var (waiting, _) = held.Request("r");

        var (half, _, none) = waiting.Set(ImmutableDictionary<string, object>.Empty.Add("a", 1));
        var (_, _, answers) = half.Set(ImmutableDictionary<string, object>.Empty.Add("b", 2));

        Assert.Empty(none);
        Assert.True(half.Waiting);
        var suspended = Assert.Single(answers).Suspended!;
        Assert.Empty(suspended.Awaiting);
        Assert.Equal(1, suspended.Variables["a"]);
        Assert.Equal(2, suspended.Variables["b"]);
    }

    [Fact]
    public void With_several_requests_waiting_the_first_gets_the_story_and_the_others_none()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);
        var (one, _) = held.Request("a");
        var (two, _) = one.Request("b");

        var (_, _, answers) = two.Set(Met());

        Assert.Equal(["a", "b"], answers.Select(answer => answer.RequestId));
        Assert.NotNull(answers[0].Suspended);
        Assert.Null(answers[1].Suspended);
    }

    [Fact]
    public void Setting_variables_with_no_story_held_is_rejected()
    {
        var (hold, result, answers) = SuspensionHold.Empty.Set(Met());

        Assert.Contains("No story", Assert.IsType<SuspensionVariablesResult.Rejected>(result).Reason);
        Assert.Empty(answers);
        Assert.Equal(SuspensionHold.Empty, hold);
    }

    [Fact]
    public void Setting_a_variable_the_story_does_not_await_is_rejected_and_changes_nothing()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);
        var values = Met().Add("mood", "grim");

        var (hold, result, answers) = held.Set(values);

        var reason = Assert.IsType<SuspensionVariablesResult.Rejected>(result).Reason;
        Assert.Contains("\"mood\"", reason);
        Assert.Contains("\"mission_deadline_met\"", reason);
        Assert.Empty(answers);
        Assert.Same(held, hold);
    }

    [Fact]
    public void Setting_a_variable_twice_is_rejected_the_second_time()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);
        var (set, _, _) = held.Set(Met());

        var (_, result, _) = set.Set(Met(false));

        Assert.Contains("awaits nothing", Assert.IsType<SuspensionVariablesResult.Rejected>(result).Reason);
    }

    [Fact]
    public void Setting_no_values_is_rejected()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);

        var (_, result, _) = held.Set(ImmutableDictionary<string, object>.Empty);

        Assert.IsType<SuspensionVariablesResult.Rejected>(result);
    }

    [Fact]
    public void Holding_a_story_replaces_the_one_held_and_gives_it_back()
    {
        var other = new SuspendedStory("other", 1, "{}");
        var (held, _, _) = SuspensionHold.Empty.Hold(Story);

        var (hold, replaced, _) = held.Hold(other);

        Assert.Equal(Story, replaced);
        Assert.Equal(other, hold.Held);
    }

    [Fact]
    public void A_new_story_that_awaits_nothing_answers_the_requests_waiting_for_the_one_it_replaces()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);
        var (waiting, _) = held.Request("a");

        var (_, _, answers) = waiting.Hold(Story);

        Assert.Equal([new SuspensionAnswer("a", Story)], answers);
    }

    [Fact]
    public void Drop_LetsGoOfTheHeldStory_AndGivesItBack()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Story);

        var (hold, dropped, answers) = held.Drop();
        var (_, later) = hold.Request("a");

        Assert.Equal(Story, dropped);
        Assert.Empty(answers);
        Assert.Equal([new SuspensionAnswer("a", null)], later);
    }

    [Fact]
    public void Drop_AnswersTheRequestsWaitingForItsVariables_WithoutAStory()
    {
        var (held, _, _) = SuspensionHold.Empty.Hold(Awaiting);
        var (waiting, _) = held.Request("a");

        var (hold, dropped, answers) = waiting.Drop();

        Assert.Equal(Awaiting, dropped);
        Assert.Equal([new SuspensionAnswer("a", null)], answers);
        Assert.Equal(SuspensionHold.Empty, hold);
    }

    [Fact]
    public void Drop_WithNothingHeld_DropsNothing()
    {
        var (hold, dropped, answers) = SuspensionHold.Empty.Drop();

        Assert.Null(dropped);
        Assert.Empty(answers);
        Assert.Equal(SuspensionHold.Empty, hold);
    }
}
