#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>One type of traffic car the spawner may spawn, and how often relative to the other types.</summary>
[Tool]
[GlobalClass]
public partial class CarTypeResource : Resource
{
    private PackedScene? _scene;
    private float _weight = 1;

    /// <summary>The car's scene: a <c>CarNode</c> root with a positive, finite <c>Bounds</c> box.</summary>
    [ExportCategory("Car type")]
    [Export]
    public PackedScene? Scene
    {
        get => _scene;
        set
        {
            if (ReferenceEquals(_scene, value))
                return;
            _scene = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// This type's share of the traffic, relative to the other types: weights 3 and 1 make three in four cars this type.
    /// 0 leaves the type out.
    /// </summary>
    [Export(PropertyHint.Range, "0,100,0.1,or_greater")]
    public float Weight
    {
        get => _weight;
        set
        {
            if (_weight == value)
                return;
            _weight = value;
            EmitChanged();
        }
    }
}
