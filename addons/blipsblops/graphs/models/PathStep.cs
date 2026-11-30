namespace BlipsAndBlops.Graphs;

public sealed record PathStep<TNode, TTraversal>(
    TNode Destination,
    TTraversal Traversal,
    double Cost);
