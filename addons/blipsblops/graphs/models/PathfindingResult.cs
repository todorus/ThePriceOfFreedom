using System;

namespace BlipsAndBlops.Graphs;

public sealed record PathfindingResult<TNode, TTraversal>
{
    public Path<TNode, TTraversal>? Path { get; init; }
    public PathfindingFailure Failure { get; init; }
    public bool Succeeded => Failure == PathfindingFailure.None;

    private PathfindingResult(Path<TNode, TTraversal>? path, PathfindingFailure failure)
    {
        if ((failure == PathfindingFailure.None) != (path is not null))
            throw new ArgumentException("A successful result requires a path and a failed result cannot contain one.");

        Path = path;
        Failure = failure;
    }

    public static PathfindingResult<TNode, TTraversal> Success(Path<TNode, TTraversal> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new PathfindingResult<TNode, TTraversal>(path, PathfindingFailure.None);
    }

    public static PathfindingResult<TNode, TTraversal> Unreachable() =>
        new(null, PathfindingFailure.Unreachable);
}
