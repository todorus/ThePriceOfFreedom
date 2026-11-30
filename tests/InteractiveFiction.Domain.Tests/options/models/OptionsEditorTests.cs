using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Domain.Tests.options.models;

public sealed class OptionsEditorTests
{
    private static GameOptions WithMusic(float music) => GameOptions.Default with { Audio = new AudioOptions(music) };

    private static OptionsEditor Known(GameOptions options) => OptionsEditor.Empty.Answer(options, null).Editor;

    [Fact]
    public void Nothing_is_asked_before_the_owner_answers()
    {
        var (editor, request) = OptionsEditor.Empty.Edit("r1", new AudioOptions(0.5f));

        Assert.Null(request);
        Assert.Equal(OptionsEditor.Empty, editor);
        Assert.Null(editor.Shown);
    }

    [Fact]
    public void The_first_answer_is_shown()
    {
        var (editor, refresh) = OptionsEditor.Empty.Answer(GameOptions.Default, null);

        Assert.True(refresh);
        Assert.Equal(GameOptions.Default, editor.Shown);
    }

    [Fact]
    public void An_edit_asks_for_the_known_options_with_the_new_volumes()
    {
        var text = new TextOptions(150f, 600f);
        var editor = Known(new GameOptions(text));

        var (edited, request) = editor.Edit("r1", new AudioOptions(0.5f, 0.25f, 0f));

        var wanted = new GameOptions(text) { Audio = new AudioOptions(0.5f, 0.25f, 0f) };
        Assert.Equal(wanted, request);
        Assert.Equal("r1", edited.PendingId);
        Assert.Equal(wanted, edited.Shown);
    }

    [Fact]
    public void An_edit_asks_for_volumes_within_bounds()
    {
        var (_, request) = Known(GameOptions.Default).Edit("r1", new AudioOptions(2f, -1f));

        Assert.Equal(new AudioOptions(1f, 0f), request!.Audio);
    }

    [Fact]
    public void An_edit_that_changes_nothing_asks_nothing()
    {
        var editor = Known(GameOptions.Default);

        var (edited, request) = editor.Edit("r1", AudioOptions.Default);

        Assert.Null(request);
        Assert.Equal(editor, edited);
    }

    [Fact]
    public void The_answer_to_the_latest_edit_settles_it_without_moving_the_sliders()
    {
        var (editor, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));

        var (answered, refresh) = editor.Answer(WithMusic(0.5f), "r1");

        Assert.False(refresh);
        Assert.Null(answered.PendingId);
        Assert.Equal(WithMusic(0.5f), answered.Known);
        Assert.Equal(WithMusic(0.5f), answered.Shown);
    }

    [Fact]
    public void An_answer_to_an_older_edit_does_not_move_the_sliders_back()
    {
        var (first, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));
        var (second, _) = first.Edit("r2", new AudioOptions(0.25f));

        var (answered, refresh) = second.Answer(WithMusic(0.5f), "r1");

        Assert.False(refresh);
        Assert.Equal("r2", answered.PendingId);
        Assert.Equal(WithMusic(0.5f), answered.Known);
        Assert.Equal(WithMusic(0.25f), answered.Shown);
    }

    [Fact]
    public void A_change_from_elsewhere_while_waiting_is_known_but_not_shown()
    {
        var (editor, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));

        var (answered, refresh) = editor.Answer(WithMusic(0.75f), null);

        Assert.False(refresh);
        Assert.Equal(WithMusic(0.75f), answered.Known);
        Assert.Equal(WithMusic(0.5f), answered.Shown);
    }

    [Fact]
    public void A_change_from_elsewhere_while_idle_is_shown()
    {
        var (answered, refresh) = Known(GameOptions.Default).Answer(WithMusic(0.75f), null);

        Assert.True(refresh);
        Assert.Equal(WithMusic(0.75f), answered.Shown);
    }

    [Fact]
    public void The_same_options_again_while_idle_need_no_refresh()
    {
        var (_, refresh) = Known(GameOptions.Default).Answer(GameOptions.Default, null);

        Assert.False(refresh);
    }

    [Fact]
    public void An_answer_that_differs_from_the_latest_edit_is_shown()
    {
        var (editor, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));

        var (answered, refresh) = editor.Answer(WithMusic(0.4f), "r1");

        Assert.True(refresh);
        Assert.Equal(WithMusic(0.4f), answered.Shown);
    }

    [Fact]
    public void Rejecting_the_latest_edit_goes_back_to_the_known_options()
    {
        var (editor, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));

        var (rejected, refresh) = editor.Reject("r1");

        Assert.True(refresh);
        Assert.Null(rejected.PendingId);
        Assert.Equal(GameOptions.Default, rejected.Shown);
    }

    [Fact]
    public void Rejecting_an_older_edit_changes_nothing()
    {
        var (first, _) = Known(GameOptions.Default).Edit("r1", new AudioOptions(0.5f));
        var (second, _) = first.Edit("r2", new AudioOptions(0.25f));

        var (rejected, refresh) = second.Reject("r1");

        Assert.False(refresh);
        Assert.Equal(second, rejected);
    }
}
