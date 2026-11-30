using InteractiveFiction.Credits.Dto;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>What the root of a <see cref="CreditsListNode"/>'s entry scene implements, to show one person's page.</summary>
public interface ICreditEntry
{
    /// <summary>Shows the person's page, before any of its pairs.</summary>
    void ShowCredit(CreditDto credit);

    /// <summary>Shows <paramref name="pair"/> (counting from 0) of the page's pairs.</summary>
    void ShowPair(int pair);
}
