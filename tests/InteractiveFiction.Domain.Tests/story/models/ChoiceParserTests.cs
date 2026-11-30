using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class ChoiceParserTests
{
    private sealed record Marked(string Parser, string Text) : IChoice;

    /// <summary>Recognises text that starts with its prefix.</summary>
    private sealed class PrefixParser(string prefix) : IChoiceParser
    {
        public int Asked { get; private set; }

        public IChoice? Parse(string text)
        {
            Asked++;
            return text.StartsWith(prefix, StringComparison.Ordinal) ? new Marked(prefix, text) : null;
        }
    }

    [Fact]
    public void TextChoiceParser_ReadsAnyTextAsItself()
    {
        Assert.Equal(new TextChoice("  Ask Kimi  "), new TextChoiceParser().Parse("  Ask Kimi  "));
    }

    [Fact]
    public void Master_GivesTheChoiceOfTheFirstParserThatRecognisesTheText()
    {
        var a = new PrefixParser("A");
        var ab = new PrefixParser("AB");
        var master = new MasterChoiceParser([a, ab]);

        Assert.Equal(new Marked("A", "ABC"), master.Parse("ABC"));
        Assert.Equal(0, ab.Asked);
    }

    [Fact]
    public void Master_AsksTheNextParser_WhenOneDoesNotRecogniseTheText()
    {
        var master = new MasterChoiceParser([new PrefixParser("X"), new PrefixParser("A")]);

        Assert.Equal(new Marked("A", "ABC"), master.Parse("ABC"));
    }

    [Fact]
    public void Master_FallsBackToText_WhenTextIsLast()
    {
        var master = new MasterChoiceParser([new PrefixParser("X"), new TextChoiceParser()]);

        Assert.Equal(new TextChoice("Ask Kimi"), master.Parse("Ask Kimi"));
    }

    [Fact]
    public void Master_GivesNull_WhenNoParserRecognisesTheText()
    {
        Assert.Null(new MasterChoiceParser([new PrefixParser("X")]).Parse("Ask Kimi"));
        Assert.Null(new MasterChoiceParser([]).Parse("Ask Kimi"));
    }
}
