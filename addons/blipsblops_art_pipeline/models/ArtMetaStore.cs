#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>
/// Reads and writes an asset's <see cref="ArtStatus"/> in its own JSON sidecar next to it, so two people changing
/// different assets never touch the same file. Paths are file system paths, not <c>res://</c> ones.
/// </summary>
public static class ArtMetaStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    private sealed record Sidecar(ArtStatus Status);

    /// <summary>The asset's status, or <see cref="ArtStatus.Placeholder"/> when its sidecar is missing or unreadable.</summary>
    public static ArtStatus Load(string assetPath)
    {
        var sidecar = ArtAssets.SidecarPath(assetPath);
        if (!File.Exists(sidecar))
            return ArtStatus.Placeholder;
        try
        {
            var status = JsonSerializer.Deserialize<Sidecar>(File.ReadAllText(sidecar), Options)?.Status;
            return status is { } known && Enum.IsDefined(known) ? known : ArtStatus.Placeholder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return ArtStatus.Placeholder;
        }
    }

    /// <summary>Writes the asset's sidecar, or deletes it for <see cref="ArtStatus.Placeholder"/>.</summary>
    /// <exception cref="IOException">The sidecar could not be written or deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The sidecar could not be written or deleted.</exception>
    public static void Save(string assetPath, ArtStatus status)
    {
        if (status == ArtStatus.Placeholder)
        {
            Remove(assetPath);
            return;
        }
        File.WriteAllText(ArtAssets.SidecarPath(assetPath), JsonSerializer.Serialize(new Sidecar(status), Options) + "\n");
    }

    /// <summary>
    /// Saves the status to every asset, carrying on past any that fail, so one locked sidecar does not keep the rest
    /// from being saved.
    /// </summary>
    /// <returns>The assets that could not be saved, in the order given; empty when all were.</returns>
    public static IReadOnlyList<ArtSaveFailure> SaveAll(IEnumerable<string> assetPaths, ArtStatus status)
    {
        var failures = new List<ArtSaveFailure>();
        foreach (var assetPath in assetPaths)
        {
            try
            {
                Save(assetPath, status);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                failures.Add(new ArtSaveFailure(assetPath, e.Message));
            }
        }
        return failures;
    }

    /// <summary>Takes the sidecar of an asset that moved along with it, replacing any stale one at the destination.</summary>
    /// <remarks>Does nothing when the old asset has no sidecar, so it is safe to call for a sidecar that already moved.</remarks>
    public static void Move(string oldAssetPath, string newAssetPath)
    {
        var sidecar = ArtAssets.SidecarPath(oldAssetPath);
        if (File.Exists(sidecar))
            File.Move(sidecar, ArtAssets.SidecarPath(newAssetPath), overwrite: true);
    }

    /// <summary>
    /// Takes every sidecar still left under a folder that moved to its asset's new place in the moved folder, if that
    /// asset is there. Sidecars whose asset did not arrive stay where they are.
    /// </summary>
    public static void MoveFolder(string oldFolder, string newFolder)
    {
        if (!Directory.Exists(oldFolder))
            return;
        foreach (var sidecar in Directory.EnumerateFiles(oldFolder, "*" + ArtAssets.SidecarExtension, SearchOption.AllDirectories).ToList())
        {
            var oldAsset = sidecar[..^ArtAssets.SidecarExtension.Length];
            var newAsset = Path.Combine(newFolder, Path.GetRelativePath(oldFolder, oldAsset));
            if (File.Exists(newAsset))
                Move(oldAsset, newAsset);
        }
    }

    /// <summary>Deletes the asset's sidecar, if it has one.</summary>
    public static void Remove(string assetPath)
    {
        var sidecar = ArtAssets.SidecarPath(assetPath);
        if (File.Exists(sidecar))
            File.Delete(sidecar);
    }
}
