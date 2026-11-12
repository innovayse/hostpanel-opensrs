using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

/// <summary>The rules for a domain name: the one form the plugin sends and gives back as the reference.</summary>
public sealed class OpenSrsDomainNameTests
{
    /// <summary>
    /// A name in capitals with a trailing dot and surrounding blanks is written in lower case without them.
    /// </summary>
    [Fact]
    public void Parse_UpperCaseWithTrailingDot_IsNormalized()
    {
        var name = OpenSrsDomainName.Parse("  Example.COM. ");

        Assert.NotNull(name);
        Assert.Equal("example.com", name.Value);
    }

    /// <summary>An internationalized name becomes its ASCII form, the one OpenSRS addresses it by.</summary>
    [Fact]
    public void Parse_InternationalizedName_BecomesPunycode()
    {
        var name = OpenSrsDomainName.Parse("bücher.example");

        Assert.NotNull(name);
        Assert.Equal("xn--bcher-kva.example", name.Value);
    }

    /// <summary>Text that is not a domain name is refused.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nodots")]
    [InlineData("-bad.example")]
    [InlineData("bad-.example")]
    [InlineData("a..example")]
    [InlineData("with space.example")]
    [InlineData("under_score.example")]
    [InlineData("<x>.example")]
    public void Parse_NotADomainName_ReturnsNull(string? text)
    {
        Assert.Null(OpenSrsDomainName.Parse(text));
    }

    /// <summary>A label of 64 characters is too long, and one of 63 is fine.</summary>
    [Fact]
    public void Parse_LabelLength_IsLimitedTo63()
    {
        Assert.NotNull(OpenSrsDomainName.Parse(new string('a', 63) + ".example"));
        Assert.Null(OpenSrsDomainName.Parse(new string('a', 64) + ".example"));
    }

    /// <summary>The name prints as itself, because the reference the host keeps is the name.</summary>
    [Fact]
    public void ToString_ValidName_PrintsTheName()
    {
        Assert.Equal("example.com", OpenSrsDomainName.Parse("Example.com")?.ToString());
    }
}
