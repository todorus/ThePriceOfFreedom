#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Where a sign hangs on a gantry. Once the gantries are placed (<see cref="OnPlaced"/>) it hangs a sign, picked from
/// the collection by the gantry's seed and its own <see cref="Slot"/>, in every gantry's copy of it. A sign hangs with
/// its origin on the marker, turned with it: the marker's +Z faces the drivers coming at the gantry.
/// </summary>
[Tool]
[GlobalClass]
public partial class SignSlotNode : Marker3D
{
    private readonly List<Node> _signs = [];
    private PackedScene? _preview;
    private Node? _shown;

    /// <summary>Which slot of the gantry this is; slots that differ pick their signs apart.</summary>
    [Export] public int Slot { get; set; }

    /// <summary>A sign to show here in the editor only, to place the slot by. The game ignores it.</summary>
    [Export]
    public PackedScene? Preview
    {
        get => _preview;
        set
        {
            _preview = value;
            if (IsInsideTree())
                ShowPreview();
        }
    }

    public override void _Ready() => ShowPreview();

    /// <summary>Where every gantry stands. Connect the prefab root's <c>Placed</c> here.</summary>
    public void OnPlaced(GantryFramesDto frames)
    {
        foreach (var sign in _signs)
        {
            RemoveChild(sign);
            sign.QueueFree();
        }
        _signs.Clear();

        var instances = frames.In(Transform);
        for (var i = 0; i < instances.Length && i < frames.Seeds.Length; i++)
        {
            if (SignPick.Index(frames.Seeds[i], Slot, frames.Signs.Length) is not { } pick)
                break;
            if (Instantiate(frames.Signs[pick]) is not { } sign)
                continue;
            sign.Name = $"Sign{i}";
            sign.Transform = instances[i];
            AddChild(sign);
            _signs.Add(sign);
        }
    }

    private void ShowPreview()
    {
        if (!Engine.IsEditorHint())
            return;
        if (_shown is not null)
        {
            RemoveChild(_shown);
            _shown.QueueFree();
            _shown = null;
        }

        // Left without an owner, so it is never saved with the scene.
        if (Instantiate(Preview) is { } sign)
            AddChild(_shown = sign, false, InternalMode.Back);
    }

    private Node3D? Instantiate(PackedScene? scene)
    {
        if (scene is null || !scene.CanInstantiate())
        {
            GD.PushWarning($"{nameof(SignSlotNode)} '{Name}': a sign in the collection cannot be instanced.");
            return null;
        }

        var node = scene.Instantiate();
        if (node is Node3D sign)
            return sign;
        GD.PushWarning($"{nameof(SignSlotNode)} '{Name}': the sign '{scene.ResourcePath}' needs a Node3D root.");
        node.Free();
        return null;
    }
}
