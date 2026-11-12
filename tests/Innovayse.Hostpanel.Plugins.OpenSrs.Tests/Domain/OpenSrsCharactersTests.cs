using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

/// <summary>What can be sent to OpenSRS at all.</summary>
public sealed class OpenSrsCharactersTests
{
    /// <summary>Text, white space an XML document keeps and a pair of surrogates are carried.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Example Person")]
    [InlineData("line one\nline two\tend\r")]
    [InlineData("pair \uD83D\uDE00 end")]
    public void IsCarriedByXml_Carriable_IsTrue(string? text)
    {
        Assert.True(OpenSrsCharacters.IsCarriedByXml(text));
    }

    /// <summary>A control character, a lone surrogate and a non character are not carried.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("bell\u0007")]
    [InlineData("null\u0000")]
    [InlineData("escape\u001b")]
    [InlineData("lone \uD83D end")]
    [InlineData("lone \uDE00 end")]
    [InlineData("\uFFFE")]
    public void IsCarriedByXml_NotCarriable_IsFalse(string text)
    {
        Assert.False(OpenSrsCharacters.IsCarriedByXml(text));
    }

    /// <summary>Printable ASCII is a header value, and nothing else is.</summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it is a header value.</param>
    [Theory]
    [InlineData("reseller", true)]
    [InlineData("person@example.test", true)]
    [InlineData("two words", true)]
    [InlineData("tab\there", false)]
    [InlineData("line\r\nbreak", false)]
    [InlineData("caf\u00e9", false)]
    [InlineData("\u007f", false)]
    public void IsPrintableAscii_Text_IsDecidedByTheCharacters(string text, bool expected)
    {
        Assert.Equal(expected, OpenSrsCharacters.IsPrintableAscii(text));
    }
}
