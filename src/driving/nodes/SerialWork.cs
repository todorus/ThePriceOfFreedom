#nullable enable

using System;
using System.Threading.Tasks;
using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Runs a node's steps one after another, in the order they were asked for, each on the main thread between whatever it
/// awaits off it. A part of the driving scene that works out its share of a changed road off the main thread takes in
/// each revision in order through it, so a later revision always builds on what the one before left. A step that fails
/// is reported and does not stop the ones after it; once the node is freed, the steps still waiting are dropped.
/// </summary>
internal sealed class SerialWork(Node owner)
{
    private Task _tail = Task.CompletedTask;

    /// <summary>Runs <paramref name="step"/> once every step asked for before it has run.</summary>
    public void Then(Func<Task> step) => _tail = Run(_tail, step);

    private async Task Run(Task before, Func<Task> step)
    {
        await before;
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
            return;
        try
        {
            await step();
        }
        catch (Exception error)
        {
            GD.PushError($"{owner.Name}: {error}");
        }
    }
}
