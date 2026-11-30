#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// The characters taking part in a dialogue, standing in a row: one <see cref="Entry"/> per character, handed their
/// full sprite (<see cref="CharacterRepresentationResource.Full"/>), in the order they are given (their stage order,
/// see <see cref="CharacterResource.Order"/>). Each stands in a slot of this node's full height, as wide as the width
/// allows when split between them but never wider than <see cref="ListenerWidthShare"/> of it, spread from the left
/// edge to the right edge (<see cref="CastRow"/>). A lone member stands at the right edge when their authored order
/// is positive, otherwise at the left edge. When the cast changes, those who stay move to their new slot over
/// <see cref="ResizeDuration"/>. The one who speaks grows out of their slot, up to <see cref="SpeakerWidthShare"/>,
/// in front of the others and without moving them, over <see cref="SpeakerScaleDuration"/>; during narration nobody
/// does. The entry scene decides how a character looks in their slot: how their sprite scales
/// and aligns, how they fade in and out, and how they look while another speaks (<see cref="IDialogCastEntry"/>).
/// </summary>
/// <remarks>
/// Every <see cref="ShowCast"/> carries the whole cast, so it only has to match it: whoever is not in it leaves,
/// whoever is new comes, at their place in the order given, and whoever comes back while still leaving comes back
/// where they stand. One who leaves keeps their slot until they are gone, and the others then spread out again. It
/// never catches the mouse, so the map under it stays usable.
/// </remarks>
public partial class DialogCastNode : Container
{
    /// <summary>Where each character's full sprite is found, by the character's id.</summary>
    [Export] public CharacterRegistryResource? CharacterRegistry { get; set; }

    /// <summary>One character; its root implements <see cref="IDialogCastEntry"/>.</summary>
    [ExportCategory("Entries")]
    [Export] public PackedScene? Entry { get; set; }

    /// <summary>The widest a listener may be, as a share of this node's width; the slots are this wide at most.</summary>
    [ExportCategory("Layout")]
    [Export(PropertyHint.Range, "0,1,0.01")] public float ListenerWidthShare { get; set; } = 0.3f;

    /// <summary>
    /// The widest the speaker may be, as a share of this node's width. They grow out of their slot by this share over
    /// <see cref="ListenerWidthShare"/>, so among more members than fit at full size they grow by the same ratio.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float SpeakerWidthShare { get; set; } = 0.4f;

    /// <summary>How long a character takes to move and resize to a new slot when the cast changes, in seconds.</summary>
    [Export] public float ResizeDuration { get; set; } = 0.6f;

    /// <summary>How long a character takes to grow when they start speaking, or shrink when they stop, in seconds.</summary>
    [Export] public float SpeakerScaleDuration { get; set; } = 0.3f;

    /// <summary>A character's entry, in the order shown; one that is leaving keeps its place until it has gone.</summary>
    private sealed class Member(string id, int order, Control control, IDialogCastEntry entry)
    {
        public string Id { get; } = id;

        /// <summary>The authored order when this member joined; positive places a lone member at the right edge.</summary>
        public int Order { get; } = order;
        public Control Control { get; } = control;
        public IDialogCastEntry Entry { get; } = entry;
        public bool Leaving { get; set; }

        /// <summary>The slot it was last given; <c>null</c> until it has been placed.</summary>
        public Rect2? Slot { get; set; }

        /// <summary>Where it was last sent: its slot, or grown out of it while speaking.</summary>
        public Rect2? Rect { get; set; }

        public Tween? Move { get; set; }
    }

    private readonly List<Member> _cast = [];
    private readonly HashSet<string> _warned = [];
    private Vector2 _arrangedSize;
    private string _speaker = "";

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    /// <summary>
    /// Shows these characters, by id in the order they stand, left to right, with <paramref name="speaker"/> speaking
    /// (<c>""</c> for narration: everyone). Connect the presenter's <c>CastChanged</c> here.
    /// </summary>
    public void ShowCast(string[] members, string speaker)
    {
        _speaker = speaker;
        foreach (var member in _cast.Where(member => !member.Leaving && !members.Contains(member.Id)).ToList())
            Leave(member);

        var joined = new HashSet<Member>();
        foreach (var id in members)
        {
            if (_cast.FirstOrDefault(member => member.Id == id) is { } present)
            {
                // Back before they had gone: they come back where they stand.
                if (present.Leaving)
                {
                    present.Leaving = false;
                    joined.Add(present);
                    present.Entry.Enter(Speaking(id, speaker));
                }
                continue;
            }
            if (FullSprite(id) is not { } texture || Instantiate() is not ({ } control, { } entry))
                continue;

            AddChild(control);
            var order = CharacterRegistry?.GetCharacter(id)?.ToCharacter().Order ?? 0;
            var joining = new Member(id, order, control, entry);
            _cast.Add(joining);
            joined.Add(joining);
            entry.ShowCharacter(texture);
            entry.Enter(Speaking(id, speaker));
        }

        Order(members);
        foreach (var member in _cast.Where(member => !member.Leaving && !joined.Contains(member)))
            member.Entry.ShowSpeaking(Speaking(member.Id, speaker));
        QueueSort();
    }

    /// <summary>
    /// Puts those who stay in the order of <paramref name="members"/>, in the places they hold between them; those who
    /// leave keep theirs. Children follow, since the layout reads them in that order.
    /// </summary>
    private void Order(string[] members)
    {
        var staying = _cast.Where(member => !member.Leaving).OrderBy(member => Array.IndexOf(members, member.Id)).ToList();
        var next = 0;
        for (var i = 0; i < _cast.Count; i++)
            if (!_cast[i].Leaving)
                _cast[i] = staying[next++];

        for (var i = 0; i < _cast.Count; i++)
            MoveChild(_cast[i].Control, i);
    }

    /// <summary>The member leaves where they stand; once they are gone, their entry is freed and the others close up.</summary>
    private void Leave(Member member)
    {
        member.Leaving = true;
        member.Entry.Leave(() =>
        {
            if (!member.Leaving || !_cast.Remove(member))
                return;
            member.Move?.Kill();
            RemoveChild(member.Control);
            member.Control.QueueFree();
            QueueSort();
        });
    }

    public override void _Notification(int what)
    {
        if (what == NotificationSortChildren)
            Arrange();
    }

    /// <summary>
    /// Gives every member their slot, grown out of it for the speaker, who is drawn in front. Every one is put there at
    /// once when this node changed size. One placed for the first time appears in their slot, and if they speak grows
    /// out of it over <see cref="SpeakerScaleDuration"/>; one whose slot moved goes there over
    /// <see cref="ResizeDuration"/>, and one who only started or stopped speaking over
    /// <see cref="SpeakerScaleDuration"/>.
    /// </summary>
    private void Arrange()
    {
        var resized = Size != _arrangedSize;
        _arrangedSize = Size;

        var loneOrder = _cast.Count == 1 ? _cast[0].Order : 0;
        var slots = CastRow.Slots(_cast.Count, Size.X, ListenerWidthShare, loneOrder);
        for (var i = 0; i < slots.Count; i++)
        {
            var member = _cast[i];
            var speaks = !member.Leaving && member.Id == _speaker;
            var target = speaks ? CastRow.Speaking(slots[i], Size.X, ListenerWidthShare, SpeakerWidthShare) : slots[i];
            var slot = new Rect2(slots[i].X, 0f, slots[i].Width, Size.Y);
            var rect = new Rect2(target.X, 0f, target.Width, Size.Y);
            member.Control.ZIndex = speaks ? 1 : 0;
            if (member.Rect == rect && member.Slot == slot && !resized)
                continue;

            var first = member.Slot is null;
            // A newcomer appears in their slot, at a listener's size; one who speaks grows from there while fading in.
            var duration = first || member.Slot == slot ? SpeakerScaleDuration : ResizeDuration;
            member.Slot = slot;
            member.Rect = rect;
            member.Move?.Kill();
            member.Move = null;
            if (first)
                FitChildInRect(member.Control, slot);
            if ((resized && !first) || duration <= 0f || (first && rect == slot))
            {
                FitChildInRect(member.Control, rect);
                continue;
            }

            var move = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            move.TweenProperty(member.Control, "position", rect.Position, duration);
            move.TweenProperty(member.Control, "size", rect.Size, duration);
            member.Move = move;
        }
    }

    private static bool Speaking(string id, string speaker) => speaker.Length == 0 || speaker == id;

    /// <summary>A new entry, or <c>null</c> (with one warning) when there is no entry scene that honours the contract.</summary>
    private (Control, IDialogCastEntry)? Instantiate()
    {
        if (Entry is null)
        {
            Warn("#entry", $"{nameof(DialogCastNode)} '{Name}' has no {nameof(Entry)} scene, so it shows nobody.");
            return null;
        }

        var node = Entry.Instantiate();
        if (node is Control control and IDialogCastEntry entry)
        {
            control.MouseFilter = MouseFilterEnum.Ignore;
            return (control, entry);
        }

        node.Free();
        Warn("#entry", $"{nameof(DialogCastNode)} '{Name}': the root of its {nameof(Entry)} scene is not a Control implementing {nameof(IDialogCastEntry)}, so it shows nobody.");
        return null;
    }

    private Texture2D? FullSprite(string id)
    {
        if (CharacterRegistry is null)
        {
            Warn("", $"{nameof(DialogCastNode)} '{Name}' has no {nameof(CharacterRegistry)}, so it shows nobody.");
            return null;
        }

        if (CharacterRegistry.GetCharacter(id)?.Representation?.Full is { } full)
            return full;

        Warn(id, $"{nameof(DialogCastNode)} '{Name}': the character '{id}' has no full sprite in the registry, so they are not shown.");
        return null;
    }

    /// <summary>Warns once per key, so a character without a sprite does not warn on every line.</summary>
    private void Warn(string key, string message)
    {
        if (_warned.Add(key))
            GD.PushWarning(message);
    }
}
