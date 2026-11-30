namespace InteractiveFiction.Controls.Models;

/// <summary>The way the player is playing: what input instructions show.</summary>
public enum InputScheme
{
    /// <summary>No input has been seen yet, so a display shows nothing for now.</summary>
    Unknown = 0,

    /// <summary>The keyboard and the mouse.</summary>
    KeyboardMouse = 1,

    /// <summary>A controller: its buttons, sticks and triggers.</summary>
    Controller = 2,
}
