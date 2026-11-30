using System.Collections.Generic;

namespace BlipsAndBlops.Influence;

/// <summary>Scores a context and declares the analysis products needed to do so.</summary>
public interface IInfluenceEvaluator<TContext, TRequirement>
{
    IReadOnlyCollection<TRequirement> Requirements { get; }
    InfluenceEvaluation Evaluate(TContext context);
}
