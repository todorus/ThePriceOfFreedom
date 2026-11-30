using System;
using System.Collections.Generic;
using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// Solves the minimum-cost assignment problem using the Hungarian algorithm (Kuhn-Munkres).
///
/// Given an N×M cost matrix (N workers, M jobs where M ≤ N), finds the assignment
/// of M jobs to M of the N workers that minimises total cost. Returns an array
/// where result[j] = index of the worker assigned to job j.
///
/// Complexity: O(M² × N) — for squad sizes (N ≤ 20) this is negligible.
///
/// Usage (raw cost matrix):
///   float[,] cost = new float[workers, jobs];  // cost[w, j] = cost of assigning worker w to job j
///   int[] assignment = MinCostAssignment.Solve(cost);
///   // assignment[j] = worker index assigned to job j
///
/// Usage (XZ positions):
///   int[] assignment = MinCostAssignment.SolveXZ(workerPositions, jobPositions);
///   // assignment[j] = worker index assigned to job j
/// </summary>
public static class MinCostAssignment
{
    /// <summary>
    /// Convenience overload: builds a squared XZ-distance cost matrix from world-space positions
    /// and solves the assignment problem. Y is ignored (treats the world as a 2D plane).
    ///
    /// Workers = positions of the agents to be assigned (N entries).
    /// Jobs    = target positions to assign to (M entries, M ≤ N).
    /// Returns an array of length M where result[j] = worker index assigned to job j.
    /// </summary>
    public static int[] SolveXZ(IReadOnlyList<Vector3> workers, IReadOnlyList<Vector3> jobs)
    {
        int n = workers.Count;
        int m = jobs.Count;

        if (n == 0 || m == 0)
            return Array.Empty<int>();

        var cost = new float[n, m];
        for (int w = 0; w < n; w++)
        {
            for (int j = 0; j < m; j++)
            {
                float dx = workers[w].X - jobs[j].X;
                float dz = workers[w].Z - jobs[j].Z;
                cost[w, j] = dx * dx + dz * dz;
            }
        }

        return Solve(cost);
    }

    /// <summary>
    /// Finds the minimum-cost assignment of jobs to workers.
    /// </summary>
    /// <param name="cost">
    /// Cost matrix [N × M] where N = number of workers (rows), M = number of jobs (columns).
    /// N must be ≥ M. cost[w, j] is the cost of assigning worker w to job j.
    /// </param>
    /// <returns>
    /// Array of length M where result[j] = worker index assigned to job j.
    /// </returns>
    public static int[] Solve(float[,] cost)
    {
        int n = cost.GetLength(0); // workers (rows)
        int m = cost.GetLength(1); // jobs (columns)

        if (n < m)
            throw new ArgumentException(
                $"More jobs ({m}) than workers ({n}). Workers must be ≥ jobs.");

        if (m == 0)
            return Array.Empty<int>();

        // Pad to square N×N with zero-cost dummy jobs.
        int size = n;
        var c = new float[size, size];
        for (int i = 0; i < size; i++)
            for (int j = 0; j < size; j++)
                c[i, j] = j < m ? cost[i, j] : 0f;

        // Hungarian algorithm — potential-based (Jonker-Volgenant style).
        // u[i] = potential for worker i, v[j] = potential for job j.
        var u = new float[size + 1];
        var v = new float[size + 1];
        var match = new int[size + 1]; // match[j] = worker assigned to job j (1-based), 0 = unmatched
        var way = new int[size + 1];   // way[j] = previous job in augmenting path

        for (int i = 1; i <= size; i++)
        {
            match[0] = i;
            int j0 = 0;
            var minv = new float[size + 1];
            var used = new bool[size + 1];

            for (int j = 0; j <= size; j++)
            {
                minv[j] = float.MaxValue;
                used[j] = false;
            }

            do
            {
                used[j0] = true;
                int i0 = match[j0];
                float delta = float.MaxValue;
                int j1 = -1;

                for (int j = 1; j <= size; j++)
                {
                    if (used[j]) continue;
                    float cur = c[i0 - 1, j - 1] - u[i0] - v[j];
                    if (cur < minv[j])
                    {
                        minv[j] = cur;
                        way[j] = j0;
                    }
                    if (minv[j] < delta)
                    {
                        delta = minv[j];
                        j1 = j;
                    }
                }

                for (int j = 0; j <= size; j++)
                {
                    if (used[j])
                    {
                        u[match[j]] += delta;
                        v[j] -= delta;
                    }
                    else
                    {
                        minv[j] -= delta;
                    }
                }

                j0 = j1;
            }
            while (match[j0] != 0);

            // Augment along the path.
            do
            {
                int j1 = way[j0];
                match[j0] = match[j1];
                j0 = j1;
            }
            while (j0 != 0);
        }

        // Extract result: for each real job j (0-based), result[j] = worker index (0-based).
        var result = new int[m];
        for (int j = 1; j <= m; j++)
            result[j - 1] = match[j] - 1;

        return result;
    }
}

