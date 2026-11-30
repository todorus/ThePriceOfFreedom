using System.Collections.Immutable;
using System.Globalization;
using BlipsAndBlops.EventBus.Model;
using Ink.Runtime;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// One running ink story and the external functions features have bound to it. Each <see cref="Read"/> is one
/// transaction: every function the story calls while reading reads and changes the same
/// <see cref="WorldTransaction"/>, so a read sees the changes made earlier in it, by any feature. The read returns
/// the transaction for the caller to commit.
/// </summary>
/// <remarks>
/// This is a runtime adapter around ink's own <see cref="Ink.Runtime.Story"/>, which is mutable: reading and
/// choosing advance it. It holds a transaction only while a read runs, and functions called outside one throw.
/// Features never see the ink story itself. They bind functions with <see cref="Query"/> (lookahead-safe reads),
/// <see cref="Change"/> (changes, which ink never runs during its lookahead) and <see cref="Direct"/> (directions
/// for whoever shows the story, which ink never runs during its lookahead either).
/// </remarks>
public sealed class StoryRuntime : IIdentifiable
{
    private readonly Ink.Runtime.Story _story;
    private readonly HashSet<string> _bound = new(StringComparer.Ordinal);
    private WorldTransaction? _transaction;
    private ImmutableList<IStoryDirection> _directions = [];

    /// <summary>A story from the JSON that inky or inklecate exports.</summary>
    /// <param name="id">Which story this is, such as its path, for telemetry and correlation.</param>
    /// <param name="json">The compiled story.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is empty.</exception>
    /// <exception cref="StoryLoadException">The JSON is not a story this runtime can play.</exception>
    public StoryRuntime(string id, string json)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(json);

        Id = id;
        try
        {
            _story = new Ink.Runtime.Story(json.TrimStart('﻿'));
        }
        catch (Exception exception)
        {
            throw new StoryLoadException(id, exception);
        }

        // A missing binding is a mistake in the game, not something to paper over with the ink fallback.
        _story.allowExternalFunctionFallbacks = false;
        Externals = ExternalsCalledIn(_story.mainContentContainer);
    }

    public string Id { get; }

    /// <summary>Every external function the story calls, in the order first found.</summary>
    public ImmutableList<string> Externals { get; }

    /// <summary>Every function bound to the story, by any integration, in no particular order.</summary>
    public ImmutableHashSet<string> Bound => _bound.ToImmutableHashSet(StringComparer.Ordinal);

    /// <summary>The functions the story calls that nothing has bound yet. The story is ready once this is empty.</summary>
    public ImmutableList<string> MissingBindings => Externals.Where(name => !_bound.Contains(name)).ToImmutableList();

    /// <summary>Whether <see cref="Read"/> can read another line. When it cannot, the story waits for a choice or has ended.</summary>
    public bool CanContinue => _story.canContinue;

    /// <summary>The choices the story offers now; empty while it can continue or once it has ended.</summary>
    public ImmutableList<StoryChoice> Choices =>
        _story.currentChoices
            .Select(choice => new StoryChoice(choice.index, choice.text, (choice.tags ?? []).ToImmutableList()))
            .ToImmutableList();

    /// <summary>Whether the story has nothing more to read and no choice to make.</summary>
    public bool HasEnded => !_story.canContinue && _story.currentChoices.Count == 0;

    /// <summary>
    /// Reads the next line, as one transaction that starts from <paramref name="world"/> at
    /// <paramref name="revision"/>. A read that fails discards its changes; the story is not usable after it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The story cannot continue, or a read is already running.</exception>
    /// <exception cref="StoryReadException">The story or one of its functions failed.</exception>
    public StoryRead Read(GameWorld world, long revision)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_transaction is not null)
            throw new InvalidOperationException($"Story \"{Id}\" is already being read.");
        if (!_story.canContinue)
            throw new InvalidOperationException($"Story \"{Id}\" cannot continue; it waits for a choice or has ended.");

        _transaction = new WorldTransaction(world, revision);
        _directions = [];
        try
        {
            var text = _story.Continue();
            var tags = (_story.currentTags ?? []).ToImmutableList();
            return new StoryRead(text.TrimEnd('\n', '\r'), tags, Choices, _transaction, _directions);
        }
        catch (Exception exception)
        {
            throw new StoryReadException(Id, exception);
        }
        finally
        {
            _transaction = null;
            _directions = [];
        }
    }

    /// <summary>Picks one of <see cref="Choices"/> by its index, after which the story can continue.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no choice with this index.</exception>
    public void Choose(int index)
    {
        if (index < 0 || index >= _story.currentChoices.Count)
            throw new ArgumentOutOfRangeException(
                nameof(index), index, $"Story \"{Id}\" offers {_story.currentChoices.Count} choices.");

        _story.ChooseChoiceIndex(index);
    }

    /// <summary>
    /// Where the story is, and everything it has read and chosen, as ink's saved state (JSON), for
    /// <see cref="RestoreState"/> to pick up from in another runtime of the same story. The bindings are not part of it.
    /// </summary>
    /// <exception cref="InvalidOperationException">A read is running.</exception>
    public string SaveState()
    {
        ThrowIfReading();
        return _story.state.ToJson();
    }

    /// <summary>
    /// Picks the story up where <see cref="SaveState"/> left it: the next <see cref="Read"/> goes on from there. Call it
    /// before the first read; functions already bound stay bound.
    /// </summary>
    /// <exception cref="InvalidOperationException">A read is running.</exception>
    /// <exception cref="StoryLoadException">The state is not one ink can load for this story.</exception>
    public void RestoreState(string state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ThrowIfReading();

        try
        {
            _story.state.LoadJson(state);
        }
        catch (Exception exception)
        {
            throw new StoryLoadException(Id, exception);
        }
    }

    /// <summary>
    /// Sets the story's global variable <paramref name="name"/> to <paramref name="value"/>, such as a value the game
    /// hands a resumed story. The story must declare it (<c>VAR name = …</c>); ink cannot set any other.
    /// </summary>
    /// <exception cref="InvalidOperationException">A read is running.</exception>
    /// <exception cref="StoryVariableException">The story does not declare the variable, or cannot hold the value.</exception>
    public void SetVariable(string name, object value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfReading();

        try
        {
            _story.variablesState[name] = value;
        }
        catch (Exception exception)
        {
            throw new StoryVariableException(Id, name, exception);
        }
    }

    /// <summary>The value of the story's global variable <paramref name="name"/>; <c>null</c> if it declares none.</summary>
    public object? Variable(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        return _story.variablesState[name];
    }

    private void ThrowIfReading()
    {
        if (_transaction is not null)
            throw new InvalidOperationException($"Story \"{Id}\" is being read.");
    }

    /// <summary>Binds a function that reads the world. Ink may call it while looking ahead, so it must not change anything.</summary>
    /// <exception cref="InvalidOperationException">A function with this name is already bound.</exception>
    public void Query<TResult>(string name, Func<GameWorld, TResult> query)
    {
        Claim(name);
        _story.BindExternalFunction(name, () => (object)query(Current(name).World)!, lookaheadSafe: true);
    }

    /// <inheritdoc cref="Query{TResult}"/>
    public void Query<T1, TResult>(string name, Func<GameWorld, T1, TResult> query)
    {
        Claim(name);
        _story.BindExternalFunction<T1>(name, a => query(Current(name).World, a)!, lookaheadSafe: true);
    }

    /// <inheritdoc cref="Query{TResult}"/>
    public void Query<T1, T2, TResult>(string name, Func<GameWorld, T1, T2, TResult> query)
    {
        Claim(name);
        _story.BindExternalFunction<T1, T2>(name, (a, b) => query(Current(name).World, a, b)!, lookaheadSafe: true);
    }

    /// <inheritdoc cref="Query{TResult}"/>
    public void Query<T1, T2, T3, TResult>(string name, Func<GameWorld, T1, T2, T3, TResult> query)
    {
        Claim(name);
        _story.BindExternalFunction<T1, T2, T3>(
            name, (a, b, c) => query(Current(name).World, a, b, c)!, lookaheadSafe: true);
    }

    /// <summary>
    /// Binds a function that changes the world: it gets the read's transaction and returns it with its changes.
    /// Ink never calls it while looking ahead. Each call is recorded in the transaction's calls.
    /// </summary>
    /// <exception cref="InvalidOperationException">A function with this name is already bound.</exception>
    public void Change<T1>(string name, Func<WorldTransaction, T1, WorldTransaction> change)
    {
        Claim(name);
        _story.BindExternalFunction<T1>(
            name, a => Apply(name, t => change(t, a), a), lookaheadSafe: false);
    }

    /// <inheritdoc cref="Change{T1}"/>
    public void Change<T1, T2>(string name, Func<WorldTransaction, T1, T2, WorldTransaction> change)
    {
        Claim(name);
        _story.BindExternalFunction<T1, T2>(
            name, (a, b) => Apply(name, t => change(t, a, b), a, b), lookaheadSafe: false);
    }

    /// <inheritdoc cref="Change{T1}"/>
    public void Change<T1, T2, T3>(string name, Func<WorldTransaction, T1, T2, T3, WorldTransaction> change)
    {
        Claim(name);
        _story.BindExternalFunction<T1, T2, T3>(
            name, (a, b, c) => Apply(name, t => change(t, a, b, c), a, b, c), lookaheadSafe: false);
    }

    /// <inheritdoc cref="Change{T1}"/>
    public void Change<T1, T2, T3, T4>(string name, Func<WorldTransaction, T1, T2, T3, T4, WorldTransaction> change)
    {
        Claim(name);
        _story.BindExternalFunction<T1, T2, T3, T4>(
            name, (a, b, c, d) => Apply(name, t => change(t, a, b, c, d), a, b, c, d), lookaheadSafe: false);
    }

    /// <summary>
    /// Binds a function that gives a direction to whoever shows the story, such as a character leaving the stage. It
    /// reads the read's world, to check what it is given, and changes nothing; the direction is returned with the read,
    /// in the order given. Ink never calls it while looking ahead, so each call gives its direction once.
    /// </summary>
    /// <exception cref="InvalidOperationException">A function with this name is already bound.</exception>
    public void Direct(string name, Func<GameWorld, IStoryDirection> direct)
    {
        Claim(name);
        _story.BindExternalFunction(name, () => Give(name, direct), lookaheadSafe: false);
    }

    /// <inheritdoc cref="Direct(string, Func{GameWorld, IStoryDirection})"/>
    public void Direct<T1>(string name, Func<GameWorld, T1, IStoryDirection> direct)
    {
        Claim(name);
        _story.BindExternalFunction<T1>(name, a => Give(name, world => direct(world, a)), lookaheadSafe: false);
    }

    private void Give(string name, Func<GameWorld, IStoryDirection> direct)
    {
        var direction = direct(Current(name).World)
            ?? throw new InvalidOperationException($"Story function \"{name}\" of \"{Id}\" gave no direction.");
        _directions = _directions.Add(direction);
    }

    private void Apply(string name, Func<WorldTransaction, WorldTransaction> change, params object?[] arguments)
    {
        var transaction = Current(name);
        _transaction = change(transaction).Record(Call(name, arguments));
    }

    private WorldTransaction Current(string name) =>
        _transaction ?? throw new InvalidOperationException(
            $"Story function \"{name}\" of \"{Id}\" was called outside a read.");

    private void Claim(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!_bound.Add(name))
            throw new InvalidOperationException($"Story function \"{name}\" of \"{Id}\" is already bound.");
    }

    private static string Call(string name, object?[] arguments) =>
        $"{name}({string.Join(", ", arguments.Select(Format))})";

    private static string Format(object? argument) => argument switch
    {
        null => "null",
        string text => $"\"{text}\"",
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => argument.ToString() ?? "",
    };

    /// <summary>The name of every external function a divert in the content calls.</summary>
    private static ImmutableList<string> ExternalsCalledIn(Container root)
    {
        var found = ImmutableList.CreateBuilder<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<Ink.Runtime.Object>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case Divert { isExternal: true } divert when seen.Add(divert.targetPathString):
                    found.Add(divert.targetPathString);
                    break;
                case Container container:
                    var children = container.content
                        .Concat((IEnumerable<Ink.Runtime.Object>?)container.namedOnlyContent?.Values ?? [])
                        .ToList();
                    for (var i = children.Count - 1; i >= 0; i--)
                        pending.Push(children[i]);
                    break;
            }
        }
        return found.ToImmutable();
    }
}
