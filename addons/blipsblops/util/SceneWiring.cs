using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// Reports scene connections that should be there but are not. The editor drops a connection
/// silently when it saves a scene whose target method it cannot resolve, as it does while the C#
/// assembly is not built, and a receiver that is never called simply does nothing.
/// </summary>
public static class SceneWiring
{
    /// <summary>
    /// Pushes an error unless some signal is connected to <paramref name="method"/> on
    /// <paramref name="node"/>. Call it from <c>_Ready</c>: a scene's connections are made when it is
    /// instantiated, before its nodes enter the tree.
    ///
    /// Only nodes authored in a scene (those with an <see cref="Node.Owner"/>) are checked; a node
    /// built in code is wired, or called directly, by the code that builds it.
    /// </summary>
    public static void RequireIncomingConnection(this Node node, StringName method)
    {
        if (node.Owner is null)
            return;

        foreach (var connection in node.GetIncomingConnections())
            if (connection["callable"].AsCallable().Method == method)
                return;

        GD.PushError(
            $"{node.GetType().Name} '{node.GetPath()}' has no signal connected to {method}. " +
            $"Connect it in '{node.Owner.SceneFilePath}'; without it the node never receives what it needs.");
    }
}
