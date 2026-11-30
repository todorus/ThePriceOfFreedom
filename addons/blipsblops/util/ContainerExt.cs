using System.Collections.Generic;
using Godot;

namespace BlipsAndBlops.Util;

public static class ContainerExt
{
    /// <summary>The meta key under which <see cref="SyncChildren"/> marks the scene a child was made from.</summary>
    private static readonly StringName EntrySceneMeta = "list_entry_scene";

    public static void ClearChildren(this Container container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }

    public static void ClearChildren(this Node container)
    {
        foreach (var child in container.GetChildren())
        {
            child.QueueFree();
        }
    }

    /// <summary>
    /// Makes the container's children one instance of each of <paramref name="scenes"/>, in that order, for a list node
    /// (see <c>docs/architecture.md</c>, <i>List nodes</i>). A child made from the same scene at the same index is kept;
    /// any other child at that index is replaced, and any child past the end is removed. Removed children are taken
    /// out of the tree at once and freed. Removing a child can raise its signals (Godot raises <c>mouse_exited</c> on
    /// a hovered control), so a caller whose list reacts to those must not sync again in the middle of a sync: the
    /// container refuses that removal, which Godot logs as an error.
    /// </summary>
    /// <returns>The children, in the order of <paramref name="scenes"/>, for the caller to hand each its data.</returns>
    public static IReadOnlyList<Node> SyncChildren(this Container container, IReadOnlyList<PackedScene> scenes)
    {
        var children = new List<Node>(scenes.Count);
        for (var index = 0; index < scenes.Count; ++index)
        {
            var scene = scenes[index];
            var current = index < container.GetChildCount() ? container.GetChild(index) : null;
            if (current is not null && MadeFrom(current, scene))
            {
                children.Add(current);
                continue;
            }

            if (current is not null)
                Remove(container, current);

            var entry = scene.Instantiate();
            entry.SetMeta(EntrySceneMeta, scene);
            container.AddChild(entry);
            container.MoveChild(entry, index);
            children.Add(entry);
        }

        // Each surplus child is removed once, from a snapshot: Godot refuses a removal while the container is already
        // adding or removing children (for instance, when a removed child's signal syncs it again), and a loop on the
        // child count would then never end.
        var surplus = new List<Node>();
        for (var index = scenes.Count; index < container.GetChildCount(); ++index)
            surplus.Add(container.GetChild(index));
        foreach (var child in surplus)
            Remove(container, child);

        return children;
    }

    private static bool MadeFrom(Node child, PackedScene scene) =>
        child.HasMeta(EntrySceneMeta) && child.GetMeta(EntrySceneMeta).AsGodotObject() == scene;

    private static void Remove(Container container, Node child)
    {
        container.RemoveChild(child);
        child.QueueFree();
    }
}
