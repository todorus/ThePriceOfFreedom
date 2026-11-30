#nullable enable
using BlipsAndBlops.Util;
using Godot;

/// <summary>
/// Loads a scene for a verification. It runs the .NET finalizers that are due first (see <see cref="Finalizers"/>):
/// a verification that frees a scene and loads it again, such as a run with the scene's own connections and then one
/// with them deferred, can otherwise get back a cached resource whose C# wrapper was collected but not yet finalized,
/// and the debug build stops with exit code 134.
/// </summary>
public static class VerificationScene
{
    public static PackedScene Load(string path)
    {
        Finalizers.Drain();
        return GD.Load<PackedScene>(path);
    }
}
