#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Credits.Dto;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// One person's page of the credits: the root of <c>scenes/credits/credit_entry.tscn</c>. It hands the role and the name
/// to its labels, hiding the role when there is none, tells the text and the images which side of the page they are on,
/// and, as each of the page's pairs starts (<see cref="ShowPair"/>), hands its image, or none, to the picture.
/// </summary>
/// <remarks>
/// In its scene: <see cref="RoleChangedEventHandler"/> → the role's <c>Label.set_text</c>,
/// <see cref="RoleShownEventHandler"/> → the role's <c>set_visible</c>, <see cref="NameChangedEventHandler"/> → the
/// name's <c>Label.set_text</c>, <see cref="ImageClearedEventHandler"/> → the picture's <c>CreditImageNode.Clear</c>,
/// <see cref="ImageChangedEventHandler"/> → the picture's <c>CreditImageNode.ShowTexture</c>,
/// <see cref="ImageShownEventHandler"/> → the image's <c>set_visible</c>, and <see cref="MirroredChangedEventHandler"/>
/// → the text's and the image's <c>MirroredPlacementNode.OnMirroredChanged</c>. It is a <see cref="Control"/>, so it
/// may be the root of a page that lays out its children by their anchors, or of any container.
/// </remarks>
[GlobalClass]
public partial class CreditEntryNode : Control, ICreditEntry
{
    /// <summary>What the person did.</summary>
    [Signal] public delegate void RoleChangedEventHandler(string role);

    /// <summary>Whether there is a role to show.</summary>
    [Signal] public delegate void RoleShownEventHandler(bool shown);

    /// <summary>Who the person is.</summary>
    [Signal] public delegate void NameChangedEventHandler(string name);

    /// <summary>The page is shown afresh: it starts without an image.</summary>
    [Signal] public delegate void ImageClearedEventHandler();

    /// <summary>The image of the pair that starts; <c>null</c> for a pair without one.</summary>
    [Signal] public delegate void ImageChangedEventHandler(Texture2D? image);

    /// <summary>Whether any of the page's pairs has an image to show.</summary>
    [Signal] public delegate void ImageShownEventHandler(bool shown);

    /// <summary>Whether the page shows mirrored: the images on the left and the text on the right.</summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    private ImmutableList<Texture2D?> _images = [];

    public void ShowCredit(CreditDto credit)
    {
        _images = credit.Pairs.Select(pair => pair.Image).ToImmutableList();
        EmitSignal(SignalName.RoleChanged, credit.Value.Role);
        EmitSignal(SignalName.RoleShown, credit.Value.Role.Length > 0);
        EmitSignal(SignalName.NameChanged, credit.Value.Name);
        EmitSignal(SignalName.ImageCleared);
        EmitSignal(SignalName.ImageShown, _images.Any(image => image is not null));
        EmitSignal(SignalName.MirroredChanged, credit.Mirrored);
    }

    public void ShowPair(int pair)
    {
        if (pair >= 0 && pair < _images.Count)
            EmitSignal(SignalName.ImageChanged, _images[pair]!);
    }
}
