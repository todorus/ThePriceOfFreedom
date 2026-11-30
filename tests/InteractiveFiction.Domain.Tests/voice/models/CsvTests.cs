using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

public sealed class CsvTests
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("a, b", "\"a, b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("one\ntwo", "\"one\ntwo\"")]
    [InlineData("one\r\ntwo", "\"one\ntwo\"")]
    [InlineData(" padded ", "\" padded \"")]
    public void Fields_AreQuoted_OnlyWhenTheyNeedToBe(string? value, string expected)
    {
        Assert.Equal(expected, Csv.Field(value));
    }

    [Fact]
    public void Rows_EndInCrLf_AfterTheHeader()
    {
        Assert.Equal("a,b\r\n1,2\r\n3,\"x,y\"\r\n", Csv.Write(["a", "b"], [["1", "2"], ["3", "x,y"]]));
    }

    [Fact]
    public void ARow_OfTheWrongLength_Throws()
    {
        Assert.Throws<ArgumentException>(() => Csv.Write(["a", "b"], [["1"]]));
    }
}
