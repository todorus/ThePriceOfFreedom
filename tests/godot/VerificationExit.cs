#nullable enable
using BlipsAndBlops.Util;
using Godot;

/// <summary>
/// Ends a verification scene with its exit code. It runs the .NET finalizers that are due before it quits (see
/// <see cref="Finalizers"/>): one run while the engine shuts down, after Godot has cleared its resource cache, crashes
/// it (a segfault in the finalizer, so exit code 134 instead of the scene's own, after its pass marker was printed).
/// </summary>
public static class VerificationExit
{
    public static void Quit(Node node, int exitCode = 0)
    {
        Finalizers.Drain();
        node.GetTree().Quit(exitCode);
    }
}
