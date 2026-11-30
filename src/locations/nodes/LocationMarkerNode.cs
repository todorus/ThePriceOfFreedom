#nullable enable

using Godot;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Dto;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// The root of a marker scene that shows a location on the map. It is placed where the location lies; the scene
/// itself decides how high above that the marker hovers. It passes what it shows on through signals, so the scene's
/// own nodes display it: the location's name, and the conversations and missions offered there
/// (<see cref="OptionsChangedEventHandler"/>), and tells whoever placed it when the player points at or presses one of
/// them.
/// </summary>
/// <remarks>
/// The marker is lit while its location is focused (<see cref="SetFocused"/>: one of its options is under the mouse, or
/// it is focused with the keys or a controller), or while it is where the option picked takes the player
/// (<see cref="SetDestination"/>): its colour is then <see cref="HoverColor"/>, its dot glows at
/// <see cref="HoverGlow"/>, and the dot rises by <see cref="HoverLift"/>, so it lies over a route drawn across it.
/// <para>
/// A marker that is not shown (<see cref="SetShown"/>) fades its head out (its name, the line down to the dot and its
/// options) and keeps only its dot on the map.
/// </para>
/// <para>
/// The scene draws the name and the options as controls, laid out by a container that follows the head's point on
/// screen (<c>ScreenAnchorNode</c> and <c>ScreenFollowerNode</c>), so they keep their spacing however many options
/// there are.
/// </para>
/// </remarks>
public partial class LocationMarkerNode : Node3D
{
    /// <summary>The name of the location shown.</summary>
    [Signal] public delegate void NameChangedEventHandler(string name);

    /// <summary>
    /// The marker's colour, for its label, dot and line: <see cref="HoverColor"/> while lit, else
    /// <see cref="NormalColor"/>.
    /// </summary>
    [Signal] public delegate void ColorChangedEventHandler(Color color);

    /// <summary>How strongly the marker's dot glows: <see cref="HoverGlow"/> while lit, else <see cref="NormalGlow"/>.</summary>
    [Signal] public delegate void GlowChangedEventHandler(float energy);

    /// <summary>How far the marker's dot rises above where it rests: <see cref="HoverLift"/> while lit, else 0.</summary>
    [Signal] public delegate void DotLiftChangedEventHandler(float lift);

    /// <summary>
    /// How see-through the marker's head is, from 0 (fully shown) to 1 (gone), raised at every step of a fade.
    /// </summary>
    [Signal] public delegate void HeadTransparencyChangedEventHandler(float transparency);

    /// <summary>
    /// Whether the marker's head is drawn at all: <c>true</c> before it fades in, <c>false</c> once it has faded out.
    /// </summary>
    [Signal] public delegate void HeadVisibleChangedEventHandler(bool visible);

    /// <summary>The conversations and missions offered at the location, each with how it looks; empty for none.</summary>
    [Signal] public delegate void OptionsChangedEventHandler(MapOptionsDto options);

    /// <summary>The mouse entered the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionHoveredEventHandler(int index);

    /// <summary>The mouse left the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionUnhoveredEventHandler(int index);

    /// <summary>The player pressed the option that is the story's choice <paramref name="index"/>.</summary>
    [Signal] public delegate void OptionPressedEventHandler(int index);

    /// <summary>The marker's colour while it is not lit.</summary>
    [ExportCategory("Look")]
    [Export] public Color NormalColor { get; set; } = new(0.2f, 1f, 0.35f);

    /// <summary>The marker's colour while it is lit: the route's neon pink.</summary>
    [Export] public Color HoverColor { get; set; } = new(1f, 0.15f, 0.75f);

    /// <summary>How strongly the dot glows while the marker is not lit.</summary>
    [Export] public float NormalGlow { get; set; } = 2.5f;

    /// <summary>How strongly the dot glows while the marker is lit.</summary>
    [Export] public float HoverGlow { get; set; } = 4.5f;

    /// <summary>
    /// How far the dot rises while the marker is lit, in map units. A route drawn across the dot lies over it unless
    /// the dot rises past the route's lift: the route to the lit marker ends on it, and should not cover it.
    /// </summary>
    [Export] public float HoverLift { get; set; } = 0.02f;

    /// <summary>How long the head takes to fade fully in or out, in seconds; 0 shows or hides it at once.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float FadeDuration { get; set; } = 0.4f;

    public string LocationId => _locationId;
    private string _locationId = "";

    private bool _focused;
    private bool _destination;
    private bool _lit;

    private bool _shown = true;
    private float _transparency;
    private Tween? _fade;

    /// <summary>Whether the marker's location is focused. A new marker is not.</summary>
    public bool Focused => _focused;

    /// <summary>Whether the marker is the destination picked, which keeps it lit. A new marker is not.</summary>
    public bool Destination => _destination;

    /// <summary>Shows the location. The resource is only read here.</summary>
    public void ShowLocation(LocationResource location)
    {
        var shown = location.ToLocation();
        _locationId = shown.Id.Value;
        EmitSignal(SignalName.NameChanged, shown.Name);
        ShowLit();
    }

    /// <summary>
    /// Makes the marker where the option picked takes the player, or not. The destination stays lit whether or not it
    /// is focused.
    /// </summary>
    public void SetDestination(bool destination)
    {
        if (_destination == destination)
            return;
        _destination = destination;
        UpdateLit();
    }

    /// <summary>
    /// Focuses the marker's location, or not: one of its options is under the mouse, or the keys or a controller
    /// focus it. A focused marker is lit.
    /// </summary>
    public void SetFocused(bool focused)
    {
        if (_focused == focused)
            return;
        _focused = focused;
        UpdateLit();
    }

    /// <summary>The options offered at the location, each with how it looks; they replace the ones shown.</summary>
    public void ShowOptions(MapOptionsDto options) => EmitSignal(SignalName.OptionsChanged, options);

    /// <summary>Connect the options' <c>OptionHovered</c> here.</summary>
    public void OnOptionHovered(int index) => EmitSignal(SignalName.OptionHovered, index);

    /// <summary>Connect the options' <c>OptionUnhovered</c> here.</summary>
    public void OnOptionUnhovered(int index) => EmitSignal(SignalName.OptionUnhovered, index);

    /// <summary>Connect the options' <c>OptionPressed</c> here.</summary>
    public void OnOptionPressed(int index) => EmitSignal(SignalName.OptionPressed, index);

    /// <summary>
    /// Shows the marker's head, or fades it out so only the dot stays. It fades over <see cref="FadeDuration"/>,
    /// from wherever a fade still running had got to; <paramref name="instant"/> skips the fade, as does a marker
    /// not yet in the tree.
    /// </summary>
    public void SetShown(bool shown, bool instant = false)
    {
        if (_shown == shown && !instant)
            return;
        _shown = shown;
        _fade?.Kill();
        _fade = null;

        var target = shown ? 0f : 1f;
        if (shown)
            EmitSignal(SignalName.HeadVisibleChanged, true);
        if (instant || FadeDuration <= 0 || !IsInsideTree())
        {
            ShowTransparency(target);
            FinishFade();
            return;
        }

        _fade = CreateTween();
        _fade.TweenMethod(
            Callable.From<float>(ShowTransparency), _transparency, target, FadeDuration * Mathf.Abs(target - _transparency));
        _fade.TweenCallback(Callable.From(FinishFade));
    }

    private void ShowTransparency(float transparency)
    {
        _transparency = transparency;
        EmitSignal(SignalName.HeadTransparencyChanged, transparency);
    }

    private void FinishFade()
    {
        _fade = null;
        if (!_shown)
            EmitSignal(SignalName.HeadVisibleChanged, false);
    }

    /// <summary>Lit while the marker's location is focused, or while it is the destination.</summary>
    private void UpdateLit()
    {
        var lit = _destination || _focused;
        if (lit == _lit)
            return;
        _lit = lit;
        ShowLit();
    }

    private void ShowLit()
    {
        EmitSignal(SignalName.ColorChanged, _lit ? HoverColor : NormalColor);
        EmitSignal(SignalName.GlowChanged, _lit ? HoverGlow : NormalGlow);
        EmitSignal(SignalName.DotLiftChanged, _lit ? HoverLift : 0f);
    }
}
