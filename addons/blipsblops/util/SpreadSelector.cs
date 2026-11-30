#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// Generic spread-aware (Poisson greedy) selection utility.
///
/// Algorithm:
///   1. All candidates already sorted by score descending.
///   2. Pick the highest effective-score candidate → add to selection.
///   3. Apply proximity penalty to every remaining candidate based on
///      distance to the just-picked position.
///   4. Repeat until <paramref name="count"/> candidates are selected.
///
/// The penalty is cumulative: a candidate near two already-selected nodes
/// receives both penalties. This naturally distributes picks across
/// different walls / sectors of the feature.
/// </summary>
public static class SpreadSelector
{
    /// <summary>
/// Performs spread-aware greedy selection over an array of candidates.
/// </summary>
/// <param name="count">Number of candidates to select.</param>
/// <param name="scores">Per-candidate composite scores.</param>
/// <param name="positions">Per-candidate world-space positions (Y is ignored).</param>
/// <param name="tieBreakers">Per-candidate sort keys for deterministic tie-breaking (ascending = preferred). May be null — falls back to index order.</param>
/// <param name="spreadWeight">Maximum proximity penalty at distance 0.</param>
/// <param name="spreadFalloff">Rate at which penalty decays with distance.</param>
/// <returns>Selected candidate indices in pick order.</returns>
    public static List<int> SelectIndices(
        int count,
        float[] scores,
        Vector3[] positions,
        IComparable[]? tieBreakers,
        float spreadWeight = 0.15f,
        float spreadFalloff = 0.5f)
    {
        int n = Math.Min(count, scores.Length);
        var selected = new List<int>(n);

        var effectiveScores = new float[scores.Length];
        Array.Copy(scores, effectiveScores, scores.Length);

        var used = new bool[scores.Length];

        for (int pick = 0; pick < n; pick++)
        {
            int bestIdx = -1;
            float bestScore = float.MinValue;

            for (int i = 0; i < scores.Length; i++)
            {
                if (used[i]) continue;

                bool betterScore = effectiveScores[i] > bestScore;
                bool equalScoreWithBetterTieBreak = false;

                if (!betterScore && effectiveScores[i] == bestScore && bestIdx >= 0)
                {
                    if (tieBreakers != null)
                        equalScoreWithBetterTieBreak = tieBreakers[i].CompareTo(tieBreakers[bestIdx]) < 0;
                    else
                        equalScoreWithBetterTieBreak = i < bestIdx;
                }

                if (betterScore || equalScoreWithBetterTieBreak)
                {
                    bestScore = effectiveScores[i];
                    bestIdx   = i;
                }
            }

            if (bestIdx < 0)
                break;

            selected.Add(bestIdx);
            used[bestIdx] = true;

            // Apply proximity penalty to remaining candidates.
            var pickedPos = new Vector2(positions[bestIdx].X, positions[bestIdx].Z);
            for (int i = 0; i < scores.Length; i++)
            {
                if (used[i]) continue;
                var pos     = new Vector2(positions[i].X, positions[i].Z);
                float dist  = pickedPos.DistanceTo(pos);
                float penalty = spreadWeight / (1.0f + dist * spreadFalloff);
                effectiveScores[i] -= penalty;
            }
        }

        return selected;
    }
}
