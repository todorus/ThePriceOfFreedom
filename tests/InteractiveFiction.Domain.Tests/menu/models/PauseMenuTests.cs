using InteractiveFiction.Menu.Models;

namespace InteractiveFiction.Domain.Tests.menu.models;

public sealed class PauseMenuTests
{
    private static PauseMenu In(PauseState state) => new(state);

    [Fact]
    public void The_game_starts_running()
    {
        Assert.Equal(PauseState.Running, PauseMenu.Running.State);
        Assert.False(PauseMenu.Running.IsPaused);
    }

    [Theory]
    [InlineData(PauseState.Paused, true)]
    [InlineData(PauseState.Options, true)]
    [InlineData(PauseState.Exiting, true)]
    public void Every_state_but_running_is_paused(PauseState state, bool paused)
    {
        Assert.Equal(paused, In(state).IsPaused);
    }

    [Fact]
    public void Pause_pauses_a_running_game()
    {
        Assert.Equal(PauseState.Paused, PauseMenu.Running.Apply(PauseInput.Pause).State);
    }

    [Theory]
    [InlineData(PauseInput.Cancel)]
    [InlineData(PauseInput.Resume)]
    [InlineData(PauseInput.OpenOptions)]
    [InlineData(PauseInput.OptionsClosed)]
    [InlineData(PauseInput.Exit)]
    public void Nothing_else_touches_a_running_game(PauseInput input)
    {
        Assert.Equal(PauseState.Running, PauseMenu.Running.Apply(input).State);
    }

    [Theory]
    [InlineData(PauseInput.Pause)]
    [InlineData(PauseInput.Cancel)]
    [InlineData(PauseInput.Resume)]
    public void The_menu_resumes_by_pause_cancel_or_resume(PauseInput input)
    {
        Assert.Equal(PauseState.Running, In(PauseState.Paused).Apply(input).State);
    }

    [Fact]
    public void Options_opens_the_options_screen()
    {
        Assert.Equal(PauseState.Options, In(PauseState.Paused).Apply(PauseInput.OpenOptions).State);
    }

    [Fact]
    public void Closing_the_options_screen_goes_back_to_the_menu()
    {
        Assert.Equal(PauseState.Paused, In(PauseState.Options).Apply(PauseInput.OptionsClosed).State);
    }

    [Theory]
    [InlineData(PauseInput.Pause)]
    [InlineData(PauseInput.Resume)]
    public void Pause_resumes_straight_from_the_options_screen(PauseInput input)
    {
        Assert.Equal(PauseState.Running, In(PauseState.Options).Apply(input).State);
    }

    [Theory]
    [InlineData(PauseInput.Cancel)]
    [InlineData(PauseInput.OpenOptions)]
    [InlineData(PauseInput.Exit)]
    public void The_hidden_buttons_do_nothing_while_the_options_screen_shows(PauseInput input)
    {
        Assert.Equal(PauseState.Options, In(PauseState.Options).Apply(input).State);
    }

    [Fact]
    public void A_late_close_after_resuming_changes_nothing()
    {
        var resumed = In(PauseState.Options).Apply(PauseInput.Pause);

        Assert.Equal(PauseState.Running, resumed.Apply(PauseInput.OptionsClosed).State);
    }

    [Fact]
    public void A_close_while_the_menu_shows_changes_nothing()
    {
        Assert.Equal(PauseState.Paused, In(PauseState.Paused).Apply(PauseInput.OptionsClosed).State);
    }

    [Fact]
    public void Exit_leaves_the_game_paused()
    {
        var exiting = In(PauseState.Paused).Apply(PauseInput.Exit);

        Assert.Equal(PauseState.Exiting, exiting.State);
        Assert.True(exiting.IsPaused);
    }

    [Theory]
    [InlineData(PauseInput.Pause)]
    [InlineData(PauseInput.Cancel)]
    [InlineData(PauseInput.Resume)]
    [InlineData(PauseInput.OpenOptions)]
    [InlineData(PauseInput.OptionsClosed)]
    [InlineData(PauseInput.Exit)]
    public void Nothing_changes_once_exiting(PauseInput input)
    {
        Assert.Equal(PauseState.Exiting, In(PauseState.Exiting).Apply(input).State);
    }

    [Fact]
    public void A_locked_menu_does_not_open()
    {
        var locked = PauseMenu.Running.Lock();

        Assert.True(locked.Locked);
        Assert.Equal(PauseState.Running, locked.Apply(PauseInput.Pause).State);
    }

    [Fact]
    public void A_menu_is_not_locked_until_asked()
    {
        Assert.False(PauseMenu.Running.Locked);
    }

    [Theory]
    [InlineData(PauseState.Paused, PauseInput.Resume)]
    [InlineData(PauseState.Paused, PauseInput.Pause)]
    [InlineData(PauseState.Options, PauseInput.Pause)]
    public void An_open_menu_that_is_locked_can_still_be_left(PauseState state, PauseInput input)
    {
        var menu = In(state).Lock().Apply(input);

        Assert.Equal(PauseState.Running, menu.State);
        Assert.Equal(PauseState.Running, menu.Apply(PauseInput.Pause).State);
    }

    [Fact]
    public void Locking_twice_is_locking_once()
    {
        var locked = PauseMenu.Running.Lock();

        Assert.Same(locked, locked.Lock());
    }
}
