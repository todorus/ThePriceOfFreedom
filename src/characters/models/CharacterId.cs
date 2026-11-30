namespace InteractiveFiction.Characters.Models;

/// <summary>
/// The id writers use in scripts to refer to a character (e.g. <c>"innkeeper"</c>). The display name lives on
/// <see cref="Character"/>.
/// </summary>
public readonly record struct CharacterId(string Value)
{
    public override string ToString() => Value;
}
