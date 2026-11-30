#nullable enable

using System.Linq;
using BlipsAndBlops.Util;
using Godot;
using InteractiveFiction.Chapters.Dto;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// The power shift screen's characters, a list node (see <c>docs/architecture.md</c>, <i>List nodes</i>): one
/// <see cref="Entry"/> per character, in order, each handed its power (<see cref="ICharacterPowerEntry"/>). It only
/// keeps its children in line with the powers; the entry scene shows them, and the container it is attached to (an
/// <see cref="HBoxContainer"/> on the screen) lays them out.
/// </summary>
/// <remarks>Connect the <c>PowerShifted</c> of <see cref="PowerShiftScreenNode"/> to <see cref="ShowPowers"/>.</remarks>
[GlobalClass]
public partial class CharacterPowersNode : Container
{
    /// <summary>One character's power; its root implements <see cref="ICharacterPowerEntry"/>.</summary>
    [ExportCategory("Entries")]
    [Export] public PackedScene? Entry { get; set; }

    /// <summary>The powers to show, in order; they replace the ones shown.</summary>
    public void ShowPowers(CharacterPowersDto powers)
    {
        if (Entry is null)
        {
            GD.PushWarning($"{Name}: no entry scene, so no power is shown.");
            return;
        }

        var entries = this.SyncChildren(Enumerable.Repeat(Entry, powers.Value.Count).ToList());
        for (var index = 0; index < entries.Count; ++index)
        {
            if (entries[index] is ICharacterPowerEntry entry)
                entry.ShowPower(powers.Value[index]);
        }
    }
}
