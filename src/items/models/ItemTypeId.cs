namespace InteractiveFiction.Items.Models;

/// <summary>
/// The id writers use in scripts to refer to an item type (e.g. <c>"gold"</c>). The display name lives on
/// <see cref="ItemType"/>.
/// </summary>
public readonly record struct ItemTypeId(string Value)
{
    public override string ToString() => Value;
}
