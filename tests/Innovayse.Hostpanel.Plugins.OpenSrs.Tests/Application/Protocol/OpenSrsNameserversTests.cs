using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Protocol;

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

    /// <summary>A list of good names is wanted in the normal form, in order.</summary>
    [Fact]
    public void Wanted_GoodNames_AreNormalizedInOrder()
    {
        var names = OpenSrsNameservers.Wanted(["NS2.example.test", " ns1.EXAMPLE.test "]);

        Assert.Equal(new[] { "ns2.example.test", "ns1.example.test" }, names);
    }

    /// <summary>An empty list asks for the defaults of OpenSRS and is a valid wish.</summary>
    [Fact]
    public void Wanted_EmptyList_IsEmptyAndNotRefused()
    {
        Assert.Empty(OpenSrsNameservers.Wanted([])!);
    }

    /// <summary>A blank entry, or one that cannot be sent, refuses the whole list.</summary>
    /// <param name="bad">The bad entry.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ns2\u0007.example.test")]
    public void Wanted_BadEntry_IsNull(string bad)
    {
        Assert.Null(OpenSrsNameservers.Wanted(["ns1.example.test", bad]));
    }
}
