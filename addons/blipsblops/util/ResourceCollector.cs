#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace BlipsAndBlops.Util;

/// <summary>
/// Gathers every standalone resource of one type in the project, for registries that a designer refreshes with a
/// button in the Inspector. Only use it in the editor: exported builds should read the registry's saved list.
/// </summary>
public static class ResourceCollector
{
    /// <summary>
    /// Every <c>.tres</c> and <c>.res</c> resource of type <typeparamref name="T"/> under <paramref name="root"/>,
    /// recursively and in path order, skipping hidden directories. Returns <c>null</c> and sets
    /// <paramref name="error"/> when two of them share an id.
    /// </summary>
    public static Array<T>? Collect<[MustBeVariant] T>(string root, Func<T, string> id, out string? error) where T : Resource
    {
        error = null;
        var found = new Array<T>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in ResourcePaths(root))
        {
            if (ResourceLoader.Load(path) is not T resource)
                continue;
            if (!ids.Add(id(resource)))
            {
                error = $"Duplicate id '{id(resource)}' at {path}.";
                return null;
            }
            found.Add(resource);
        }
        return found;
    }

    /// <summary>Saves a resource that is its own file; an unsaved or embedded resource is left to the designer.</summary>
    public static Error SaveIfStandalone(Resource resource) =>
        string.IsNullOrEmpty(resource.ResourcePath) || resource.ResourcePath.Contains("::")
            ? Error.Ok
            : ResourceSaver.Save(resource);

    private static IEnumerable<string> ResourcePaths(string root)
    {
        using var directory = DirAccess.Open(root);
        if (directory is null)
            yield break;
        var files = directory.GetFiles();
        System.Array.Sort(files, StringComparer.Ordinal);
        foreach (var file in files)
            if (file.EndsWith(".tres", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".res", StringComparison.OrdinalIgnoreCase))
                yield return root.PathJoin(file);
        var folders = directory.GetDirectories();
        System.Array.Sort(folders, StringComparer.Ordinal);
        foreach (var folder in folders)
        {
            if (folder.StartsWith('.'))
                continue;
            foreach (var path in ResourcePaths(root.PathJoin(folder)))
                yield return path;
        }
    }
}
