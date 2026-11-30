namespace InteractiveFiction.Menu.Models;

/// <summary>Where the pause menu is.</summary>
public enum PauseState
{
    /// <summary>The game runs; the menu is hidden.</summary>
    Running,

    /// <summary>The game is paused and the menu shows its buttons.</summary>
    Paused,

    /// <summary>The game is paused and the options screen is shown over it.</summary>
    Options,

    /// <summary>The game stays paused while the start menu comes in; nothing changes any more.</summary>
    Exiting,
}

/// <summary>What the player did, or what the options screen reported.</summary>
public enum PauseInput
{
    /// <summary>The <c>pause</c> action: Esc, or the controller's Options button.</summary>
    Pause,

    /// <summary>The <c>ui_cancel</c> action reached the menu: Esc, or the controller's B.</summary>
    Cancel,

    /// <summary>The Resume button.</summary>
    Resume,

    /// <summary>The Options button.</summary>
    OpenOptions,

    /// <summary>The options screen closed, by its Back button or <c>ui_cancel</c>.</summary>
    OptionsClosed,

    /// <summary>The Exit to start menu button.</summary>
    Exit,
}

/// <summary>
/// The pause menu's state. <see cref="Pause"/> and <see cref="Running"/> resume from anywhere but the exit;
/// <see cref="PauseInput.Cancel"/> resumes from the menu itself (the options screen takes its own cancel first, to go
/// back to the menu); the options screen closing is only taken in <see cref="PauseState.Options"/>, so a late close
/// after the game resumed changes nothing. Once exiting, every input is ignored. A <see cref="Locked"/> menu does not
/// open any more; one that is open when it is locked can still be left.
/// </summary>
/// <param name="State">Where the menu is.</param>
public sealed record PauseMenu(PauseState State = PauseState.Running)
{
    public static PauseMenu Running { get; } = new();

    /// <summary>
    /// Whether the menu no longer opens, such as while a failed drive waits for the player to restart or leave it.
    /// </summary>
    public bool Locked { get; init; }

    /// <summary>Whether the game is paused.</summary>
    public bool IsPaused => State != PauseState.Running;

    /// <summary>The menu after <paramref name="input"/>.</summary>
    public PauseMenu Apply(PauseInput input) => (State, input) switch
    {
        (PauseState.Running, PauseInput.Pause) when !Locked => With(PauseState.Paused),

        (PauseState.Paused, PauseInput.Pause or PauseInput.Cancel or PauseInput.Resume) => With(PauseState.Running),
        (PauseState.Paused, PauseInput.OpenOptions) => With(PauseState.Options),
        (PauseState.Paused, PauseInput.Exit) => With(PauseState.Exiting),

        (PauseState.Options, PauseInput.Pause or PauseInput.Resume) => With(PauseState.Running),
        (PauseState.Options, PauseInput.OptionsClosed) => With(PauseState.Paused),

        _ => this,
    };

    /// <summary>The menu, locked: it does not open any more, whatever the input.</summary>
    public PauseMenu Lock() => Locked ? this : this with { Locked = true };

    private PauseMenu With(PauseState state) => this with { State = state };
}
