using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class CountdownReadoutTests
{
    [Theory]
    [InlineData(0, "0:00.000")]
    [InlineData(1, "0:00.001")]
    [InlineData(999, "0:00.999")]
    [InlineData(1_000, "0:01.000")]
    [InlineData(59_999, "0:59.999")]
    [InlineData(60_000, "1:00.000")]
    [InlineData(999_873, "16:39.873")]
    [InlineData(1_000_000, "16:40.000")]
    [InlineData(7_200_000, "120:00.000")]
    public void Reads_as_minutes_seconds_and_milliseconds(long milliseconds, string text)
    {
        Assert.Equal(text, CountdownReadout.Text(TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Theory]
    [InlineData(0, "0", "00", "000")]
    [InlineData(9_050, "0", "09", "050")]
    [InlineData(999_873, "16", "39", "873")]
    [InlineData(7_200_000, "120", "00", "000")]
    public void Splits_into_minutes_seconds_and_milliseconds(long milliseconds, string minutes, string seconds, string rest)
    {
        Assert.Equal(new CountdownParts(minutes, seconds, rest), CountdownReadout.Parts(TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Fact]
    public void Its_parts_round_up_and_read_zero_for_a_negative_time_as_the_text_does()
    {
        Assert.Equal(new CountdownParts("0", "00", "001"), CountdownReadout.Parts(TimeSpan.FromTicks(1)));
        Assert.Equal(new CountdownParts("1", "00", "000"), CountdownReadout.Parts(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond * 59_999 + 5)));
        Assert.Equal(new CountdownParts("0", "00", "000"), CountdownReadout.Parts(TimeSpan.FromSeconds(-5)));
    }

    [Fact]
    public void Its_parts_read_together_as_the_text()
    {
        Assert.Equal("16:39.873", new CountdownParts("16", "39", "873").Text);
    }

    [Fact]
    public void Rounds_up_to_the_millisecond_so_it_reads_zero_only_once_the_time_has_run_out()
    {
        Assert.Equal("0:00.001", CountdownReadout.Text(TimeSpan.FromTicks(1)));
        Assert.Equal("0:01.000", CountdownReadout.Text(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond * 999 + 1)));
        Assert.Equal("1:00.000", CountdownReadout.Text(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond * 59_999 + 5)));
    }

    [Fact]
    public void A_negative_time_reads_as_zero()
    {
        Assert.Equal("0:00.000", CountdownReadout.Text(TimeSpan.FromSeconds(-5)));
    }

    [Fact]
    public void Reads_the_same_in_any_culture()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("nl-NL");
            Assert.Equal("16:39.873", CountdownReadout.Text(TimeSpan.FromMilliseconds(999_873)));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }
}
