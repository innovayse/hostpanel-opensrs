using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

/// <summary>Reading the dates of the answers.</summary>
public sealed class OpenSrsDatesTests
{
    /// <summary>A date and time in the form of OpenSRS is read as UTC.</summary>
    [Fact]
    public void Parse_ValidText_IsReadAsUtc()
    {
        var moment = OpenSrsDates.Parse("2027-03-04 12:30:15");

        Assert.Equal(new DateTimeOffset(2027, 3, 4, 12, 30, 15, TimeSpan.Zero), moment);
    }

    /// <summary>Missing text, a bare year and other forms are not guessed at.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2027")]
    [InlineData("04-MAR-2027 12:00:00")]
    public void Parse_OtherText_ReturnsNull(string? text)
    {
        Assert.Null(OpenSrsDates.Parse(text));
    }
}
