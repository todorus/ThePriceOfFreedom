namespace InteractiveFiction.Roads.Models;

/// <summary>Identifies a point of the road network. Authored nodes get a GUID; nothing shows it to the player.</summary>
public readonly record struct RoadNodeId(string Value)
{
    public override string ToString() => Value;
}
