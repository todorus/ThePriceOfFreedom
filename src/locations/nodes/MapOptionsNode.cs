#nullable enable

using System.Collections.Generic;
using System.Linq;
using BlipsAndBlops.Util;
using Godot;
using InteractiveFiction.Locations.Dto;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// Map options, a list node (see <c>docs/architecture.md</c>, <i>List nodes</i>): one <see cref="Conversation"/> per
/// conversation and one <see cref="Mission"/> per mission, in the story's order, each handed its option through
/// <see cref="IMapOptionEntry"/>. It only keeps its children in line with the options; the entry scenes draw them, and
/// the container it is attached to lays them out: an <see cref="HBoxContainer"/> for the icons over a location, a
/// <see cref="VBoxContainer"/> for the list beside the map.
/// </summary>
/// <remarks>
/// Entries that the player can point at (<see cref="IMapOptionInput"/>) are listened to, and what they say is passed
/// on as <see cref="OptionHoveredEventHandler"/>, <see cref="OptionUnhoveredEventHandler"/> and
/// <see cref="OptionPressedEventHandler"/>, with the story's index of the option.
/// </remarks>
[GlobalClass]
public partial class MapOptionsNode : Container
{
    /// <summary>The mouse entered the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionHoveredEventHandler(int index);

    /// <summary>The mouse left the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionUnhoveredEventHandler(int index);

    /// <summary>The player pressed the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionPressedEventHandler(int index);

    /// <summary>A conversation; its root implements <see cref="IMapOptionEntry"/>.</summary>
    [ExportCategory("Entries")]
    [Export] public PackedScene? Conversation { get; set; }

    /// <summary>A mission; its root implements <see cref="IMapOptionEntry"/>.</summary>
    [Export] public PackedScene? Mission { get; set; }

    // The entries listened to, so each is listened to once however often it is reused.
    private readonly HashSet<Node> _listened = new();

    /// <summary>The options to show, in order; they replace the ones shown. Connect an options signal here.</summary>
    public void ShowOptions(MapOptionsDto dto)
    {
        var scenes = new List<PackedScene>(dto.Value.Count);
        var shown = new List<MapOptionView>(dto.Value.Count);
        foreach (var view in dto.Value)
        {
            if (Scene(view.Option.Kind) is not { } scene)
            {
                GD.PushWarning($"{Name}: no entry scene for the {view.Option.Kind} option {view.Option.Index}; it is not shown.");
                continue;
            }
            scenes.Add(scene);
            shown.Add(view);
        }

        var entries = this.SyncChildren(scenes);
        _listened.RemoveWhere(entry => !entries.Contains(entry));
        for (var index = 0; index < entries.Count; ++index)
        {
            var entry = entries[index];
            if (entry is IMapOptionInput input && _listened.Add(entry))
            {
                input.OptionHovered += OnEntryHovered;
                input.OptionUnhovered += OnEntryUnhovered;
                input.OptionPressed += OnEntryPressed;
            }
            if (entry is IMapOptionEntry option)
                option.ShowOption(shown[index].Option.Index, shown[index].Option.Description, shown[index].Look);
        }
    }

    private void OnEntryHovered(int index) => EmitSignal(SignalName.OptionHovered, index);

    private void OnEntryUnhovered(int index) => EmitSignal(SignalName.OptionUnhovered, index);

    private void OnEntryPressed(int index) => EmitSignal(SignalName.OptionPressed, index);

    private PackedScene? Scene(MapOptionKind kind) => kind switch
    {
        MapOptionKind.Conversation => Conversation,
        MapOptionKind.Mission => Mission,
        _ => null,
    };
}
