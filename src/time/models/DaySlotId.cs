namespace InteractiveFiction.Time.Models;

/// <summary>
/// The id writers use in scripts to refer to a time slot (e.g. <c>"morning"</c>). The display name lives on
/// <see cref="DaySlot"/>.
/// </summary>
public readonly record struct DaySlotId(string Value)
{
    public override string ToString() => Value;
}
