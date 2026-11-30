using System.Collections.Immutable;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Roads.Models;

/// <summary>
/// Where the player's attention is on the map while a story offers conversations and missions there: which location
/// markers are shown, which location is focused, which option is pointed at, and how each option looks. A marker that
/// is not shown keeps only its dot.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="Everything"/>: before any story says anything, every marker is shown and nothing is offered.</item>
/// <item><see cref="Offer"/>: the locations with an option, and where the player is, are shown, and every option is
/// <see cref="Listed"/>. Nothing is pointed at until the player hovers an option with the mouse (<see cref="Hover"/>),
/// on the map or in the list, or steps through the list with the keys or a controller (<see cref="StepOption"/>,
/// wrapping around).</item>
/// <item><see cref="Choose"/>: only the locations of the journey stay shown, and nothing can be pointed at until the
/// next offer. Where the player arrives is the <see cref="Destination"/> until then.</item>
/// <item><see cref="Withdraw"/>: the dialog is in use, so nothing is offered or pointed at; what is shown, and the
/// destination, stay as they are.</item>
/// </list>
/// The mouse and the keys share one pointer, which the map and the list both show: hovering an option drops the
/// keys' selection, and a step starts from the option under the mouse.
/// </remarks>
public sealed record MapFocus
{
    /// <summary>Every marker is shown, and nothing is offered.</summary>
    public static readonly MapFocus Everything = new();

    private MapFocus()
    {
    }

    /// <summary>The options offered, in the story's order; empty while no offer is open.</summary>
    public ImmutableList<MapOption> Offered { get; private init; } = ImmutableList<MapOption>.Empty;

    /// <summary>The locations with an option, in the order of their first option; empty while no offer is open.</summary>
    public ImmutableList<LocationId> Locations { get; private init; } = ImmutableList<LocationId>.Empty;

    /// <summary>The markers shown; <c>null</c> for every one.</summary>
    public ImmutableHashSet<LocationId>? Shown { get; private init; }

    /// <summary>Where the player was when the options were offered, if known.</summary>
    public LocationId? Origin { get; private init; }

    /// <summary>Where the option picked takes the player, until the next offer; <c>null</c> while none is picked.</summary>
    public LocationId? Destination { get; private init; }

    /// <summary>The story's index of the option selected with the keys or a controller; <c>null</c> while none is.</summary>
    public int? Selected { get; private init; }

    /// <summary>The story's index of the option under the mouse; <c>null</c> while none is.</summary>
    public int? Hovered { get; private init; }

    /// <summary>Whether an offer is open: options can be pointed at and picked.</summary>
    public bool IsOpen => !Offered.IsEmpty;

    /// <summary>The option pointed at: under the mouse, else selected with the keys; <c>null</c> while none is.</summary>
    public MapOption? Pointed => Option(Hovered ?? Selected);

    /// <summary>The location focused: the one of the option pointed at.</summary>
    public LocationId? Focused => Pointed?.Location;

    /// <summary>
    /// The options to list beside the map: every option offered, grouped by location in the order of
    /// <see cref="Locations"/>, and in the story's order within a location. The option pointed at looks
    /// <see cref="MapOptionLook.Hover"/>, the others <see cref="MapOptionLook.Active"/>. Empty while no offer is open.
    /// </summary>
    public ImmutableList<MapOptionView> Listed =>
        Order()
            .Select(option => new MapOptionView(option, option.Index == Pointed?.Index ? MapOptionLook.Hover : MapOptionLook.Active))
            .ToImmutableList();

    public bool IsShown(LocationId location) => Shown?.Contains(location) ?? true;

    public bool IsDestination(LocationId location) => Destination == location;

    public bool IsFocused(LocationId location) => Focused == location;

    /// <summary>The options offered at <paramref name="location"/>, in the story's order.</summary>
    public ImmutableList<MapOption> At(LocationId location) =>
        Offered.Where(option => option.Location == location).ToImmutableList();

    /// <summary>The options offered at <paramref name="location"/>, each with how it looks on the map.</summary>
    public ImmutableList<MapOptionView> ViewsAt(LocationId location) =>
        At(location).Select(option => new MapOptionView(option, LookOf(option))).ToImmutableList();

    /// <summary>
    /// How <paramref name="option"/> looks on the map: <see cref="MapOptionLook.Hover"/> while pointed at,
    /// <see cref="MapOptionLook.Active"/> while its location is focused, else <see cref="MapOptionLook.Normal"/>.
    /// </summary>
    public MapOptionLook LookOf(MapOption option) =>
        option.Index == Pointed?.Index ? MapOptionLook.Hover
        : option.Location == Focused ? MapOptionLook.Active
        : MapOptionLook.Normal;

    /// <summary>The story offers these options while the player is at <paramref name="here"/>.</summary>
    public MapFocus Offer(IEnumerable<MapOption> options, LocationId? here)
    {
        ArgumentNullException.ThrowIfNull(options);

        var offered = options.ToImmutableList();
        var locations = offered.Select(option => option.Location).Distinct().ToImmutableList();
        var shown = locations.ToImmutableHashSet();
        return new MapFocus
        {
            Offered = offered,
            Locations = locations,
            Shown = here is { } origin ? shown.Add(origin) : shown,
            Origin = here,
        };
    }

    /// <summary>
    /// Selects the option <paramref name="delta"/> options along in the <see cref="Listed"/> order, wrapping around,
    /// from the option pointed at, by the keys or the mouse. With none, a step forward selects the first option and a
    /// step back the last. Without an open offer nothing can be selected.
    /// </summary>
    public MapFocus StepOption(int delta)
    {
        if (!IsOpen || delta == 0)
            return this;

        var order = Order();
        var count = order.Count;
        var index = Pointed is { } pointed ? order.FindIndex(option => option.Index == pointed.Index) : -1;
        var next = index < 0
            ? (delta > 0 ? delta - 1 : count + delta)
            : index + delta;
        next = ((next % count) + count) % count;
        return this with { Selected = order[next].Index, Hovered = null };
    }

    /// <summary>
    /// The mouse is over the option that is the story's choice <paramref name="index"/>, on the map or in the list; the
    /// keys' selection is dropped. An option not offered cannot be hovered.
    /// </summary>
    public MapFocus Hover(int index) =>
        Option(index) is null ? this : this with { Hovered = index, Selected = null };

    /// <summary>The mouse left the option <paramref name="index"/>; leaving one that is not hovered changes nothing.</summary>
    public MapFocus Unhover(int index) => Hovered == index ? this with { Hovered = null } : this;

    /// <summary>
    /// The player picked the option that is the story's choice <paramref name="index"/>. Only the locations of its
    /// journey stay shown, and nothing can be pointed at until the next offer. An option not offered cannot be
    /// picked, so the focus stays as it is.
    /// </summary>
    public MapFocus Choose(int index)
    {
        if (Option(index) is not { } chosen)
            return this;

        var shown = ImmutableHashSet.Create(chosen.Location, chosen.Arrival);
        if (chosen.Route(Origin) is { } route)
            shown = shown.Add(route.From).Add(route.To);
        return Closed() with { Shown = shown, Destination = chosen.Arrival };
    }

    /// <summary>
    /// The dialog is in use: nothing is offered or pointed at, and what is shown stays shown, as does the destination.
    /// </summary>
    public MapFocus Withdraw() => Closed();

    private MapFocus Closed() => this with
    {
        Offered = ImmutableList<MapOption>.Empty,
        Locations = ImmutableList<LocationId>.Empty,
        Selected = null,
        Hovered = null,
    };

    /// <summary>Every option offered, grouped by location in the order of <see cref="Locations"/>.</summary>
    private ImmutableList<MapOption> Order() =>
        Locations.SelectMany(location => At(location)).ToImmutableList();

    private MapOption? Option(int? index) =>
        index is { } wanted ? Offered.FirstOrDefault(option => option.Index == wanted) : null;
}
