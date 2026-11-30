#nullable enable

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>How the editor shows an <see cref="ArtStatus"/>.</summary>
public static class ArtStatusNames
{
    public static string DisplayName(ArtStatus status) => status switch
    {
        ArtStatus.Placeholder => "Placeholder",
        ArtStatus.AiGenerated => "AI generated",
        ArtStatus.Release => "Release",
        _ => status.ToString(),
    };
}
