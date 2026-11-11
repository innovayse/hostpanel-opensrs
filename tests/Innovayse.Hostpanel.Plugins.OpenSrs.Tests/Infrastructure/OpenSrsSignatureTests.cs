using System.Text;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Infrastructure;

/// <summary>The signature of a command.</summary>
public sealed class OpenSrsSignatureTests
{
    /// <summary>
    /// The signature is the digest of the digest of the document and the key, followed by the key; the expected value
    /// was made outside the plugin.
    /// </summary>
    [Fact]
    public void Sign_KnownDocument_MatchesTheReferenceValue()
    {
        var signature = OpenSrsSignature.Sign(Encoding.UTF8.GetBytes("<a>test</a>"), "secret-key");

        Assert.Equal("128def1e73b02adad1f453fd7bc8ac1b", signature);
    }

    /// <summary>A different document or key gives a different signature.</summary>
    [Fact]
    public void Sign_DifferentInput_GivesADifferentSignature()
    {
        var body = Encoding.UTF8.GetBytes("<a>test</a>");

        Assert.NotEqual(OpenSrsSignature.Sign(body, "secret-key"), OpenSrsSignature.Sign(body, "other-key"));
        Assert.NotEqual(
            OpenSrsSignature.Sign(body, "secret-key"),
            OpenSrsSignature.Sign(Encoding.UTF8.GetBytes("<a>tesT</a>"), "secret-key"));
    }
}
