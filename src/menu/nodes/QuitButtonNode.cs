#nullable enable

using BlipsAndBlops.Util;
using Godot;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The start menu's quit button: pressed, it closes the game.
/// </summary>
/// <remarks>
/// It runs the .NET finalizers that are due before it quits (see <see cref="Finalizers"/>): one run while the engine
/// shuts down, after Godot has cleared its resource cache, crashes it on the way out.
/// </remarks>
public partial class QuitButtonNode : Button
{
    public override void _Pressed()
    {
        Finalizers.Drain();
        GetTree().Quit();
    }
}
