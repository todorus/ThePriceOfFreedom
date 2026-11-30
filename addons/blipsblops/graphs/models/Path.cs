using System.Collections.Immutable;

namespace BlipsAndBlops.Graphs;

public sealed record Path<TNode, TTraversal>(
    TNode Start,
    ImmutableList<PathStep<TNode, TTraversal>> Steps,
    double TotalCost);
