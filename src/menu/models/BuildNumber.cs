namespace InteractiveFiction.Menu.Models;

/// <summary>
/// The build a release export is, as the pipeline stamps it into the project setting
/// <c>application/config/version</c> (the run's build number, such as <c>20261123.1</c>).
/// </summary>
/// <param name="Version">The build number, trimmed; empty when the project carries none.</param>
public sealed record BuildNumber(string Version)
{
    /// <summary>Reads the project setting's value, which is empty when the project carries none.</summary>
    public static BuildNumber FromVersion(string? version) => new((version ?? string.Empty).Trim());

    /// <summary>What the start menu shows: <c>Build 20261123.1</c>, or nothing when the project carries no number.</summary>
    public string Label => Version.Length == 0 ? string.Empty : $"Build {Version}";
}
