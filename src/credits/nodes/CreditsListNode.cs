#nullable enable

using System.Linq;
using BlipsAndBlops.Util;
using Godot;
using InteractiveFiction.Credits.Dto;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// The people in the credits, a list node (see <c>docs/architecture.md</c>, <i>List nodes</i>): one
/// <see cref="Entry"/> per person, in order, each handed its page (<see cref="ICreditEntry"/>). It only keeps its
/// children in line with the people; the entry scene shows them, and the container it is attached to (a
/// <see cref="VBoxContainer"/> on the credits screen, which gives each page the same height) lays them out.
/// </summary>
/// <remarks>
/// Connect the <c>PeopleChanged</c> of <see cref="CreditsScreenNode"/> to <see cref="ShowCredits"/>, and the roll's
/// <c>PairStarted</c> to <see cref="ShowPair"/>.
/// </remarks>
[GlobalClass]
public partial class CreditsListNode : Container
{
    /// <summary>One person's page; its root implements <see cref="ICreditEntry"/>.</summary>
    [ExportCategory("Entries")]
    [Export] public PackedScene? Entry { get; set; }

    /// <summary>The people to show, in order; they replace the ones shown.</summary>
    public void ShowCredits(CreditsDto people)
    {
        if (Entry is null)
        {
            GD.PushWarning($"{Name}: no entry scene, so no one is shown.");
            return;
        }

        var entries = this.SyncChildren(Enumerable.Repeat(Entry, people.Value.Count).ToList());
        for (var index = 0; index < entries.Count; ++index)
        {
            if (entries[index] is ICreditEntry entry)
                entry.ShowCredit(people.Value[index]);
        }
    }

    /// <summary>Hands <paramref name="pair"/> to the page of <paramref name="credit"/> (both counting from 0).</summary>
    public void ShowPair(int credit, int pair)
    {
        if (credit >= 0 && credit < GetChildCount() && GetChild(credit) is ICreditEntry entry)
            entry.ShowPair(pair);
    }
}
