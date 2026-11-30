#nullable enable
using System;
using System.Collections.Immutable;
using System.IO;

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>Which files are art assets, and where each one keeps its <see cref="ArtStatus"/>.</summary>
public static class ArtAssets
{
    /// <summary>Appended to an asset's full file name to name its sidecar: <c>rifle.png.artmeta</c>.</summary>
    /// <remarks>Godot knows no importer or resource type for it, so the editor neither imports nor lists it.</remarks>
    public const string SidecarExtension = ".artmeta";

    /// <summary>The extensions, dot included, of the textures, models and audio that carry a status.</summary>
    public static readonly ImmutableHashSet<string> Extensions = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        ".png", ".jpg", ".jpeg", ".webp", ".svg", ".tga", ".bmp", ".exr", ".hdr", ".ktx", ".dds",
        ".glb", ".gltf", ".fbx", ".blend", ".obj", ".dae",
        ".wav", ".ogg", ".mp3");

    public static bool IsArtAsset(string path) => Extensions.Contains(Path.GetExtension(path));

    public static string SidecarPath(string assetPath) => assetPath + SidecarExtension;
}
