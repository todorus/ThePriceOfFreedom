using System.Globalization;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class DistanceReadoutTests
{
    [Theory]
    [InlineData(3000f, "3.0 km")]
    [InlineData(2401f, "2.5 km")]
    [InlineData(2400f, "2.4 km")]
    [InlineData(1000f, "1.0 km")]
    [InlineData(999.9f, "1000 m")]
    [InlineData(901f, "910 m")]
    [InlineData(850f, "850 m")]
    [InlineData(0.2f, "10 m")]
    [InlineData(0f, "0 m")]
    [InlineData(-4f, "0 m")]
    public void Kilometres_read_in_tenths_and_the_last_kilometre_in_tens_of_metres_rounded_up(float metres, string text)
    {
        Assert.Equal(text, DistanceReadout.Text(metres, DistanceUnit.Kilometres));
    }

    [Theory]
    [InlineData(1609.344f, "1.0 mi")]
    [InlineData(2414.016f, "1.5 mi")]
    [InlineData(160.9344f, "0.1 mi")]
    [InlineData(152.4f, "500 ft")]
    [InlineData(1f, "10 ft")]
    [InlineData(0f, "0 ft")]
    public void Miles_read_in_tenths_and_the_last_tenth_in_tens_of_feet_rounded_up(float metres, string text)
    {
        Assert.Equal(text, DistanceReadout.Text(metres, DistanceUnit.Miles));
    }

    [Fact]
    public void It_only_reads_zero_once_there_is_nothing_left()
    {
        Assert.NotEqual("0 m", DistanceReadout.Text(0.001f, DistanceUnit.Kilometres));
        Assert.NotEqual("0 ft", DistanceReadout.Text(0.001f, DistanceUnit.Miles));
    }

    [Fact]
    public void It_reads_the_same_whatever_the_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("2.4 km", DistanceReadout.Text(2400, DistanceUnit.Kilometres));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void A_distance_that_is_not_a_number_reads_as_none()
    {
        Assert.Equal("0 m", DistanceReadout.Text(float.NaN, DistanceUnit.Kilometres));
    }
}
