using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

/// <summary>The one form of a nameserver name that the plugin compares and sends.</summary>
public sealed class OpenSrsNameserversTests
{
    /// <summary>A name with capitals and blanks around it is written in lower case without the blanks.</summary>
    [Fact]
    public void Normalize_NameWithCapitalsAndBlanks_IsTrimmedAndLowerCase()
    {
        Assert.Equal("ns1.example.test", OpenSrsNameservers.Normalize("  NS1.Example.TEST "));
    }

    /// <summary>A list keeps its order, and a blank entry stays an empty entry for the caller to refuse.</summary>
    [Fact]
    public void Normalize_List_KeepsTheOrderAndTheBlankEntries()
    {
        var names = OpenSrsNameservers.Normalize(["NS2.example.test", " ", "ns1.EXAMPLE.test"]);

        Assert.Equal(new[] { "ns2.example.test", string.Empty, "ns1.example.test" }, names);
    }
}
