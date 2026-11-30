#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.Util;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The nav display's icons, a list node (see <c>docs/architecture.md</c>, <i>List nodes</i>): one <see cref="Lane"/>
/// per lane, top to bottom, each told whether it is a lane of the correct fork and whether it is mirrored
/// (<see cref="INavLaneEntry"/>), or a single
/// <see cref="Finish"/> once no split is left. It only keeps its children in line with the icons; the entry scenes draw
/// them, and the container it is attached to lays them out. On a <see cref="VBoxContainer"/> with <c>alignment</c>
/// Center that fills the panel's height, they stay centred however many there are.
/// </summary>
/// <remarks>Connect the <c>IconsChanged</c> of <see cref="NavigationNode"/> to <see cref="OnIconsChanged"/>.</remarks>
[GlobalClass]
public partial class NavIconsNode : Container
{
    /// <summary>One lane; its root implements <see cref="INavLaneEntry"/>.</summary>
    [ExportCategory("Entries")]
    [Export] public PackedScene? Lane { get; set; }

    /// <summary>The finish, which stands in for every lane once no split is left.</summary>
    [Export] public PackedScene? Finish { get; set; }

    /// <summary>The icons to show, top to bottom; they replace the ones shown.</summary>
    public void OnIconsChanged(NavIconsDto dto)
    {
        var scenes = new List<PackedScene>(dto.Value.Length);
        var shown = new List<NavIcon>(dto.Value.Length);
        foreach (var icon in dto.Value)
        {
            if (Scene(icon) is not { } scene)
            {
                GD.PushWarning($"{Name}: no entry scene for the nav icon {icon}; it is not shown.");
                continue;
            }
            scenes.Add(scene);
            shown.Add(icon);
        }

        var entries = this.SyncChildren(scenes);
        for (var index = 0; index < entries.Count; ++index)
        {
            if (entries[index] is INavLaneEntry lane)
                lane.ShowLane(shown[index] == NavIcon.CorrectLane, dto.Mirrored);
        }
    }

    private PackedScene? Scene(NavIcon icon) => icon switch
    {
        NavIcon.CorrectLane or NavIcon.WrongLane => Lane,
        NavIcon.Finish => Finish,
        _ => null,
    };
}
