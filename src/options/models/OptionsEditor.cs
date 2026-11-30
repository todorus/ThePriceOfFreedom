namespace InteractiveFiction.Options.Models;

/// <summary>
/// What an options screen knows while the player changes the options: the options the owner last answered with, and
/// the latest change the screen asked for that is not answered yet. The screen shows <see cref="Shown"/>.
/// </summary>
/// <remarks>
/// <para>
/// The screen and the owner talk by request and answer, and a slider asks for a change at every step, so several
/// requests can be on their way at once. Only the latest counts: an answer to an older request, or a change someone
/// else asked for, updates <see cref="Known"/> but must not move the sliders back while a newer request is waiting.
/// </para>
/// <para>
/// Every method returns a new editor; the caller swaps it in.
/// </para>
/// </remarks>
/// <param name="Known">The options the owner last answered with; <c>null</c> until it first answers.</param>
/// <param name="PendingId">The id of the latest change asked for and not yet answered.</param>
/// <param name="Wanted">The options that change asks for.</param>
public sealed record OptionsEditor(GameOptions? Known = null, string? PendingId = null, GameOptions? Wanted = null)
{
    public static OptionsEditor Empty { get; } = new();

    /// <summary>What the screen shows: the change waiting for its answer, else the owner's options.</summary>
    public GameOptions? Shown => Wanted ?? Known;

    /// <summary>
    /// The player set the volumes to <paramref name="audio"/>. Returns the options to ask the owner for under
    /// <paramref name="requestId"/>, or <c>null</c> when there is nothing to ask: the owner's options are not known yet,
    /// or nothing changes.
    /// </summary>
    public (OptionsEditor Editor, GameOptions? Request) Edit(string requestId, AudioOptions audio)
    {
        if (Shown is not { } shown)
            return (this, null);

        var wanted = (shown with { Audio = audio }).Clamped();
        if (wanted == shown)
            return (this, null);

        return (this with { PendingId = requestId, Wanted = wanted }, wanted);
    }

    /// <summary>
    /// The owner plays with <paramref name="options"/> now, in answer to <paramref name="requestId"/> (<c>null</c> when it
    /// answers no request). <c>Refresh</c> tells whether the screen must show <see cref="Shown"/> again: when nothing was
    /// waiting, or when this answers the latest request and the owner changed what was asked for (by clamping it).
    /// </summary>
    public (OptionsEditor Editor, bool Refresh) Answer(GameOptions options, string? requestId)
    {
        if (PendingId is null)
            return (this with { Known = options }, options != Known);

        if (requestId == PendingId)
            return (new OptionsEditor(options), options != Wanted);

        return (this with { Known = options }, false);
    }

    /// <summary>
    /// The owner could not keep the change <paramref name="requestId"/>. If it is the latest, the screen goes back to the
    /// owner's options, and <c>Refresh</c> is <c>true</c>; an older request's rejection changes nothing.
    /// </summary>
    public (OptionsEditor Editor, bool Refresh) Reject(string requestId)
    {
        if (requestId != PendingId)
            return (this, false);

        return (new OptionsEditor(Known), true);
    }
}
