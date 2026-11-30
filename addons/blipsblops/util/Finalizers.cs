using System;

namespace BlipsAndBlops.Util;

/// <summary>
/// Runs the .NET finalizers that are due, so the C# wrappers of Godot objects nothing uses any more release them now,
/// on this thread's terms, instead of whenever the finalizer thread gets to them.
/// </summary>
/// <remarks>
/// Two moments need this:
/// <list type="bullet">
/// <item>Before the game quits. A wrapper finalized while the engine shuts down, after Godot has cleared its
/// resource cache, crashes it on the way out.</item>
/// <item>Before a scene is loaded again. A resource with a C# script (such as a <c>.tres</c> the scene uses) whose
/// wrapper the GC has collected, but not yet finalized, is still in Godot's resource cache. Loading the scene hands it
/// out again, and Godot cannot get its wrapper back (<c>CSharpInstance::refcount_incremented</c> finds it gone). In a
/// debug build, the finalizer then stops the engine at <c>CRASH_COND(gchandle.is_released())</c> in
/// <c>mono_object_disposed_baseref</c>, so the game exits with code 134. A release build carries on with a new
/// wrapper.</item>
/// </list>
/// It runs two passes: finalizing a scene releases its resources, and their wrappers are collected only in the next
/// pass.
/// </remarks>
public static class Finalizers
{
    public static void Drain()
    {
        for (var pass = 0; pass < 2; pass++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
