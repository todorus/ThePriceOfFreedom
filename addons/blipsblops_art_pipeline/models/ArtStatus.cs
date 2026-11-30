#nullable enable

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>How far an art asset has come on its way into the game.</summary>
/// <remarks>
/// <see cref="Placeholder"/> is the default: an asset without a sidecar is a placeholder, so no sidecar is ever
/// written for it.
/// </remarks>
public enum ArtStatus
{
    Placeholder,
    AiGenerated,
    Release,
}
