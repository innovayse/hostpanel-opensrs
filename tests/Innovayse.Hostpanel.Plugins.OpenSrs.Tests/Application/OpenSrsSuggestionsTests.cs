using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The name suggestions.</summary>
public sealed class OpenSrsSuggestionsTests
{
    /// <summary>Builds the context of a request for suggestions.</summary>
    /// <param name="limit">The most suggestions wanted.</param>
    /// <param name="query">The search term.</param>
    /// <param name="tlds">The top level domains.</param>
    /// <returns>The context.</returns>
    private static RegistrarSuggestionsContext Ask(int limit, string query = "example", params string[] tlds)
    {
        return new RegistrarSuggestionsContext(OpenSrsHarness.Connection(), query, tlds, limit);
    }

    /// <summary>Only available names are suggested, once each, up to the limit, and the command names the dotted domains.</summary>
    [Fact]
    public async Task Suggestions_Asked_ReturnsAvailableNamesWithinTheLimit()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Suggestions.AddRange(
        [
            ("one.example", "available"),
            ("taken.example", "taken"),
            ("one.example", "available"),
            ("two.example", "available"),
            ("three.example", "available"),
        ]);

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(2, "one", "com", "net"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal(["one.example", "two.example"], result.Value.Select(suggestion => suggestion.DomainName));
        Assert.All(result.Value, suggestion => Assert.Null(suggestion.PremiumPrice));
        var sent = harness.Server.Requests.Single().Attributes;
        Assert.Equal("one", sent.Text("searchstring"));
        Assert.Equal([".com", ".net"], ((OpenSrsList)sent.Get("tlds")!).Items.Cast<OpenSrsScalar>().Select(item => item.Text));
        Assert.Equal("2", sent.Assoc("service_override")!.Assoc("suggestion")!.Text("maximum"));
    }

    /// <summary>No top level domain means nothing to ask for: an empty list and no call.</summary>
    [Fact]
    public async Task Suggestions_NoTlds_IsEmptyWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(5), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value!);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A blank term, a bad limit, a malformed top level domain or an unsendable character is refused before a call.</summary>
    [Theory]
    [InlineData(5, " ", "com")]
    [InlineData(0, "term", "com")]
    [InlineData(5, "term", "com.evil")]
    [InlineData(5, "term", "")]
    [InlineData(5, "te\u0001rm", "com")]
    public async Task Suggestions_InvalidInput_IsRefusedWithoutACall(int limit, string query, string tld)
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(limit, query, tld), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A failure answer throws, so the host retries.</summary>
    [Fact]
    public async Task Suggestions_FailureAnswer_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "NAME_SUGGEST"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(430, false, null))
            : null;

        await Assert.ThrowsAnyAsync<Exception>(
            () => harness.Plugin.GetSuggestionsAsync(Ask(5, "term", "com"), CancellationToken.None));
    }
}
