namespace BlipsAndBlops.Graphs;

public readonly record struct WeightedEdge<TNode, TTraversal>(
    TNode Destination,
    double Cost,
    TTraversal Traversal);
