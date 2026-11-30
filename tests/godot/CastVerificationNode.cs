#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Shows the dialogue cast with the city map's settings (the character registry and
/// <c>scenes/dialog/cast_member.tscn</c>) on a 1000×600 stage, and checks that each member stands in their
/// <see cref="CastRow"/> slot, that those who stay move to a new slot over <see cref="DialogCastNode.ResizeDuration"/>,
/// that the speaker grows out of their slot in front of the others over <see cref="DialogCastNode.SpeakerScaleDuration"/>
/// without moving them, that the sprite stands at the bottom of its slot, fitted into it, that listeners are tinted and
/// the speaker is not, that a lone positive-order Mechanic stands right and Red alone stands left,
/// that a member who leaves keeps their slot until gone, and that one who comes back while leaving stays. With a
/// renderer it also saves a screenshot of each step to the folder given as <c>--out=&lt;folder&gt;</c> after
/// <c>--</c> (default <c>/tmp/dialog-cast</c>).
/// </summary>
public partial class CastVerificationNode : Node
{
    private const float Width = 1000f;
    private const float Height = 600f;
    private string _out = "/tmp/dialog-cast";
    private DialogCastNode _cast = null!;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        GD.Print($"ok: {message}");
    }

    public override async void _Ready()
    {
        try
        {
            foreach (var arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--out="))
                    _out = arg["--out=".Length..];
            DirAccess.MakeDirRecursiveAbsolute(_out);
            await Verify();
            GD.Print("DIALOG CAST VERIFICATION PASSED");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private const float Listener = 0.3f;
    private const float Speaker = 0.4f;

    private async Task Verify()
    {
        var stage = new ColorRect { Color = new Color(0.2f, 0.3f, 0.4f), Size = new Vector2(Width, Height) };
        AddChild(stage);
        _cast = new DialogCastNode
        {
            CharacterRegistry = GD.Load<CharacterRegistryResource>("res://content/characters/character_registry.tres"),
            Entry = VerificationScene.Load("res://scenes/dialog/cast_member.tscn"),
        };
        stage.AddChild(_cast);
        _cast.Size = new Vector2(Width, Height);
        Check(Mathf.IsEqualApprox(_cast.ListenerWidthShare, Listener) && Mathf.IsEqualApprox(_cast.SpeakerWidthShare, Speaker),
            "The cast defaults to 30% for listeners and 40% for the speaker");
        Check(Mathf.IsEqualApprox(_cast.ResizeDuration, 0.6f) && Mathf.IsEqualApprox(_cast.SpeakerScaleDuration, 0.3f),
            "The cast defaults to a 0.6 s resize and a 0.3 s speaker scale");

        var fadeIn = VerificationScene.Load("res://scenes/dialog/cast_member.tscn").Instantiate<DialogCastEntryNode>();
        Check(fadeIn.EnterFade < _cast.SpeakerScaleDuration, $"The entry fades in ({fadeIn.EnterFade} s) quicker than a speaker grows ({_cast.SpeakerScaleDuration} s)");
        fadeIn.Free();

        _cast.ShowCast(["mechanic"], "mechanic");
        await Frames(1);
        Check(Entry("mechanic").Size.X < 300f + 10f, $"The first speaker appears at a listener's size too ({Entry("mechanic").Size.X:F1} px)");
        Check(Mathf.Abs(Entry("mechanic").Position.X + Entry("mechanic").Size.X - Width) < 0.5f,
            "The first speaker starts against the right edge while growing");
        await Seconds(0.7f);
        CheckSlots("one member", "mechanic", "mechanic");
        CheckPlacement("mechanic", 600f, 400f, "The lone Mechanic speaks from the right edge");
        CheckTint("mechanic", Colors.White, "the lone speaker is in full colour");
        await Save("1-one");

        _cast.ShowCast(["mechanic"], "");
        await Seconds(0.35f);
        CheckSlots("one member, during narration", "", "mechanic");
        CheckPlacement("mechanic", 700f, 300f, "The lone Mechanic listens at the right edge during narration");
        await Save("1-one-narration");

        // Red is authored under the character id "courier".
        _cast.ShowCast(["courier", "mechanic"], "courier");
        await Frames(1);
        Check(Mathf.Abs(Entry("courier").Position.X) < 0.5f, "Red joins at the left edge");
        CheckPlacement("mechanic", 700f, 300f, "Mechanic's listener slot stays fixed when Red joins");
        await Seconds(0.15f);
        CheckPlacement("mechanic", 700f, 300f, "Mechanic's listener slot stays fixed while Red grows");
        await Seconds(0.55f);
        CheckSlots("Red joins Mechanic", "courier", "courier", "mechanic");
        CheckPlacement("courier", 0f, 400f, "Red speaks from the left edge beside Mechanic");
        await Save("1-red-joins");

        _cast.ShowCast(["mechanic"], "");
        await Seconds(0.2f);
        Check(_cast.GetChildCount() == 2, "Red still counts as a visible member while fading out");
        CheckPlacement("mechanic", 700f, 300f, "Mechanic stays right while Red leaves");
        await Seconds(1f);
        Check(_cast.GetChildCount() == 1, "Red is removed after fading out");
        CheckSlots("Mechanic after Red leaves", "", "mechanic");
        CheckPlacement("mechanic", 700f, 300f, "Mechanic remains right after Red has gone");
        await Save("1-red-left");

        _cast.ShowCast(["mechanic", "treasurer"], "treasurer");
        await Frames(1);
        var joining = Entry("treasurer");
        Check(joining.Size.X < 300f + 10f, $"A newcomer who speaks appears at a listener's size ({joining.Size.X:F1} px)");
        Check(joining.ZIndex == 1, "A newcomer who speaks is in front from the start");
        await Seconds(0.15f);
        Check(joining.Size.X > 300f + 1f && joining.Size.X < 400f - 1f, $"Halfway through growing in, the newcomer is between their sizes ({joining.Size.X:F1} px)");
        await Save("2-two-growing-in");
        await Seconds(0.2f);
        Check(Mathf.Abs(joining.Size.X - 400f) < 0.5f, $"The newcomer has grown to the speaker's size ({joining.Size.X:F1} px)");
        await Seconds(0.35f);
        CheckSlots("two members", "treasurer", "mechanic", "treasurer");
        CheckTint("mechanic", new Color(0.65f, 0.65f, 0.65f), "a listener is tinted");
        CheckTint("treasurer", Colors.White, "the speaker is in full colour");
        await Save("2-two");

        _cast.ShowCast(["mechanic", "treasurer", "heiress"], "");
        await Seconds(0.3f);
        var midway = Entry("treasurer").Position.X;
        Check(midway > 350f + 1f && midway < 600f - 1f, $"Halfway through the resize, the second member is between their slots (at {midway:F1} px)");
        await Save("3-three-resizing");
        await Seconds(0.4f);
        CheckSlots("three members, during narration", "", "mechanic", "treasurer", "heiress");
        CheckTint("mechanic", Colors.White, "during narration everyone is in full colour");
        await Save("3-three");

        _cast.ShowCast(["mechanic", "treasurer", "heiress"], "treasurer");
        await Seconds(0.15f);
        var growing = Entry("treasurer").Size.X;
        Check(growing > 300f + 1f && growing < 400f - 1f, $"Halfway through growing, the new speaker is between their sizes ({growing:F1} px)");
        Check(Entry("mechanic").Position.X == 0f && Entry("heiress").Position.X == 700f && Entry("heiress").Size.X == 300f,
            "The speaker grows without moving the others");
        await Seconds(0.2f);
        CheckSlots("the middle one speaks", "treasurer", "mechanic", "treasurer", "heiress");
        await Save("3-three-middle-speaks");

        _cast.ShowCast(["mechanic", "treasurer", "heiress"], "heiress");
        await Seconds(0.35f);
        CheckSlots("the right one speaks", "heiress", "mechanic", "treasurer", "heiress");
        await Save("3-three-right-speaks");

        _cast.ShowCast(["mechanic", "heiress"], "heiress");
        await Seconds(0.3f);
        Check(_cast.GetChildCount() == 3, "A member who leaves is still there while fading out");
        await Seconds(0.3f + 0.7f);
        Check(_cast.GetChildCount() == 2, "Once gone, the member who left is removed");
        CheckSlots("after one left", "heiress", "mechanic", "heiress");
        await Save("4-one-left");

        _cast.ShowCast(["mechanic"], "mechanic");
        await Seconds(0.2f);
        _cast.ShowCast(["mechanic", "heiress"], "heiress");
        await Seconds(1.2f);
        Check(_cast.GetChildCount() == 2, "A member who comes back while leaving stays");
        CheckSlots("after coming back", "heiress", "mechanic", "heiress");
        CheckTint("heiress", Colors.White, "the member who came back is fully shown");

        _cast.ShowCast([], "");
        await Seconds(0.7f);
        Check(_cast.GetChildCount() == 0, "Everyone leaves an empty cast");

        _cast.ShowCast(["courier"], "courier");
        await Seconds(0.7f);
        CheckSlots("Red alone", "courier", "courier");
        CheckPlacement("courier", 0f, 400f, "Red alone speaks from the left edge");
        _cast.ShowCast(["courier"], "");
        await Seconds(0.35f);
        CheckSlots("Red alone, during narration", "", "courier");
        CheckPlacement("courier", 0f, 300f, "Red alone stays left during narration");
        await Save("5-red-alone");

        _cast.ShowCast([], "");
        await Seconds(0.7f);
        Check(_cast.GetChildCount() == 0, "Red leaves an empty cast");
    }

    private DialogCastEntryNode Entry(string id) =>
        _cast.GetChildren().OfType<DialogCastEntryNode>().Single(entry =>
            entry.GetNode<TextureRect>("Fit/Sprite").Texture.ResourcePath.Contains(id, StringComparison.OrdinalIgnoreCase));

    private void CheckSlots(string what, string speaker, params string[] ids)
    {
        var loneOrder = ids.Length == 1 ? _cast.CharacterRegistry?.GetCharacter(ids[0])?.ToCharacter().Order ?? 0 : 0;
        var slots = CastRow.Slots(_cast.GetChildCount(), Width, Listener, loneOrder);
        var entries = _cast.GetChildren().OfType<DialogCastEntryNode>().ToList();
        Check(entries.Count == ids.Length, $"{what}: {ids.Length} entries");
        for (var i = 0; i < ids.Length; i++)
        {
            var entry = entries[i];
            var speaks = ids[i] == speaker;
            Check(entry == Entry(ids[i]), $"{what}: {ids[i]} stands at place {i}");
            var target = speaks ? CastRow.Speaking(slots[i], Width, Listener, Speaker) : slots[i];
            var rect = new Rect2(entry.Position, entry.Size);
            var slot = new Rect2(target.X, 0f, target.Width, Height);
            Check(rect.Position.DistanceTo(slot.Position) < 0.5f && rect.Size.DistanceTo(slot.Size) < 0.5f,
                $"{what}: {ids[i]} fills {(speaks ? "their speaking slot" : "their slot")} {slot} (is {rect})");
            Check(entry.ZIndex == (speaks ? 1 : 0), $"{what}: {ids[i]} is {(speaks ? "in front" : "behind the speaker")}");

            var sprite = entry.GetNode<TextureRect>("Fit/Sprite");
            var spriteRect = new Rect2(entry.Position + sprite.GetParent<Control>().Position + sprite.Position, sprite.Size);
            var texture = sprite.Texture.GetSize();
            Check(Mathf.Abs(spriteRect.End.Y - Height) < 0.5f, $"{what}: {ids[i]}'s feet are on the bottom edge");
            Check(spriteRect.Size.X <= slot.Size.X + 0.5f && spriteRect.Size.Y <= Height + 0.5f
                    && (Mathf.Abs(spriteRect.Size.X - slot.Size.X) < 0.5f || Mathf.Abs(spriteRect.Size.Y - Height) < 0.5f),
                $"{what}: {ids[i]}'s sprite fits their slot ({spriteRect.Size})");
            Check(Mathf.Abs(spriteRect.Size.X / spriteRect.Size.Y - texture.X / texture.Y) < 0.01f, $"{what}: {ids[i]} keeps their aspect");
            Check(Mathf.Abs(spriteRect.GetCenter().X - slot.GetCenter().X) < 0.5f, $"{what}: {ids[i]} is centred in their slot");
        }
    }

    private void CheckPlacement(string id, float x, float width, string what)
    {
        var entry = Entry(id);
        Check(Mathf.Abs(entry.Position.X - x) < 0.5f && Mathf.Abs(entry.Size.X - width) < 0.5f,
            $"{what} (x={entry.Position.X:F1}, width={entry.Size.X:F1})");
    }

    private void CheckTint(string id, Color expected, string what)
    {
        var modulate = Entry(id).Modulate;
        Check(modulate.IsEqualApprox(expected), $"{what} ({modulate})");
    }

    private async Task Save(string name)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        await Frames(2);
        GetViewport().GetTexture().GetImage().SavePng($"{_out}/{name}.png");
    }

    private async Task Seconds(float seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
