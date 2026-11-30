namespace InteractiveFiction.Locations.Models;

/// <summary>
/// The id writers use in scripts to refer to a location (e.g. <c>"tavern"</c>). The display name lives on
/// <see cref="Location"/>.
/// </summary>
public readonly record struct LocationId(string Value)
{
    public override string ToString() => Value;
}
