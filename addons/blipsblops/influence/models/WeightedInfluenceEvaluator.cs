using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BlipsAndBlops.Influence;

/// <summary>An evaluator and its non-negative contribution to a weighted mean.</summary>
public sealed record WeightedInfluenceEvaluator<TContext, TRequirement>
{
    public IInfluenceEvaluator<TContext, TRequirement> Evaluator { get; }
    public double Weight { get; }

    public WeightedInfluenceEvaluator(
        IInfluenceEvaluator<TContext, TRequirement> evaluator,
        double weight)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        if (!double.IsFinite(weight) || weight < 0)
            throw new ArgumentOutOfRangeException(nameof(weight));
        Evaluator = evaluator;
        Weight = weight;
    }
}

public readonly record struct WeightedInfluenceScore(
    double Score,
    ImmutableList<InfluenceEvaluation> Contributions);

public static class InfluenceScoring
{
    public static WeightedInfluenceScore Evaluate<TContext, TRequirement>(
        IEnumerable<WeightedInfluenceEvaluator<TContext, TRequirement>> evaluators,
        TContext context)
    {
        ArgumentNullException.ThrowIfNull(evaluators);
        var configured = evaluators.ToImmutableList();
        if (configured.Any(entry => entry is null))
            throw new ArgumentException("Weighted evaluators cannot contain a missing entry.", nameof(evaluators));
        var totalWeight = configured.Sum(entry => entry.Weight);
        if (!double.IsFinite(totalWeight) || totalWeight <= 0)
            throw new ArgumentException("At least one evaluator must have a positive weight.", nameof(evaluators));

        var contributions = configured.Select(entry => entry.Evaluator.Evaluate(context)).ToImmutableList();
        var score = configured.Zip(contributions, (entry, contribution) => entry.Weight * contribution.Score).Sum()
                    / totalWeight;
        return new WeightedInfluenceScore(Math.Clamp(score, -1, 1), contributions);
    }
}
