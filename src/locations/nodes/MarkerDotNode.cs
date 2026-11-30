#nullable enable

using Godot;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// The glowing dot that marks a spot on the map. Its look is the material override authored in the scene; give that
/// material <c>resource_local_to_scene</c>, so recolouring one dot leaves every other instance of the scene as it is.
/// </summary>
public partial class MarkerDotNode : MeshInstance3D
{
    // How high the dot rests, as placed in the scene; a lift raises it from there.
    private float? _restingHeight;

    public override void _Ready() => _restingHeight ??= Position.Y;

    /// <summary>Raises the dot this far above where it rests, in map units. Connect a lift signal here.</summary>
    public void ShowLift(float lift)
    {
        _restingHeight ??= Position.Y;
        Position = Position with { Y = _restingHeight.Value + lift };
    }

    /// <summary>Recolours the dot's glow. Connect a colour signal here.</summary>
    public void ShowColor(Color color)
    {
        if (Material() is { } material)
            material.Emission = color;
    }

    /// <summary>Sets how strongly the dot glows. Connect a glow signal here.</summary>
    public void ShowGlow(float energy)
    {
        if (Material() is { } material)
            material.EmissionEnergyMultiplier = energy;
    }

    private BaseMaterial3D? Material()
    {
        if (MaterialOverride is BaseMaterial3D material)
            return material;
        GD.PushWarning($"{nameof(MarkerDotNode)} '{Name}' has no material override to change.");
        return null;
    }
}
