using BlipsAndBlops.Telemetry;
using System.Collections.Generic;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>What one search learned about a single action available at the root.</summary>
/// <param name="Action">The root action these statistics belong to.</param>
/// <param name="Order">
/// The action's index in the root's legal-action list. It is the search's final tie-breaker, and it
/// keeps that tie-breaking meaningful in a shared tree and when standalone statistics are merged.
/// </param>
/// <param name="Visits">How many iterations passed through this action. Zero when it was never expanded.</param>
/// <param name="TotalScore">The sum of every evaluation backpropagated through this action.</param>
public sealed record MonteCarloActionStatistics<TAction>(
    TAction Action,
    int Order,
    int Visits,
    double TotalScore) : ITelemetrySerializable
{
    /// <summary>The average score behind this action, or zero while it has never been visited.</summary>
    public double MeanScore => Visits == 0 ? 0 : TotalScore / Visits;

    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new("Action", Action),
        new("Order", Order),
        new("Visits", Visits),
        new("TotalScore", TotalScore),
        new("MeanScore", MeanScore),
    ];
}
