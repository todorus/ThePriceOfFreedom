using System;

namespace BlipsAndBlops.Influence;

/// <summary>A labelled, normalized utility contribution.</summary>
public readonly record struct InfluenceEvaluation
{
    public string Label { get; }
    public double Score { get; }
    public double? Input { get; }

    public InfluenceEvaluation(string label, double score, double? input = null)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("An influence evaluation requires a label.", nameof(label));
        if (!double.IsFinite(score) || score is < -1 or > 1)
            throw new ArgumentOutOfRangeException(nameof(score), "Influence scores must be finite and between -1 and 1.");
        if (input is { } value && !double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(input), "An influence input must be finite when supplied.");

        Label = label;
        Score = score;
        Input = input;
    }
}
