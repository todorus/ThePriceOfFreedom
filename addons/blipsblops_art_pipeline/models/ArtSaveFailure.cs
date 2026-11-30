#nullable enable

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>An asset whose status <see cref="ArtMetaStore.SaveAll"/> could not save, and why.</summary>
public sealed record ArtSaveFailure(string AssetPath, string Message);
