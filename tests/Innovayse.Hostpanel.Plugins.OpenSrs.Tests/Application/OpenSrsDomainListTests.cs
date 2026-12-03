using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The list of the domains the reseller holds, read through the listing by expiry date.</summary>
public sealed class OpenSrsDomainListTests
{
    /// <summary>A clock that stands still, so the range of the listing is known.</summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2030, 6, 15, 8, 0, 0, TimeSpan.Zero);
        }
    }

    /// <summary>Builds a list over a fake that holds the given domains.</summary>
    /// <param name="pageSize">How many domains a page holds.</param>
    /// <param name="names">The domains the reseller holds.</param>
    /// <returns>The server and the list.</returns>
    private static (FakeOpenSrsServer Server, OpenSrsDomainList List) Over(int pageSize, params string[] names)
    {
        var server = new FakeOpenSrsServer { ListPageSize = pageSize };
        foreach (var name in names)
        {
            server.AddDomain(name);
        }

        return (server, new OpenSrsDomainList(OpenSrsHarness.Api(server), new FixedClock()));
    }

    /// <summary>Following the cursor to the end returns every domain once, with its expiry.</summary>
    [Fact]
    public async Task List_SeveralPages_ReturnsEveryDomainOnce()
    {
        var (server, list) = Over(2, "a.example", "b.example", "c.example");
        var seen = new List<RegistrarListedDomain>();
        string? cursor = null;

        do
        {
            var result = await list.ListAsync(
                new RegistrarDomainListContext(OpenSrsHarness.Connection(), cursor),
                CancellationToken.None);
            Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
            seen.AddRange(result.Value!.Domains);
            cursor = result.Value.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal(["a.example", "b.example", "c.example"], seen.Select(domain => domain.Domain.Name));
        Assert.All(seen, domain => Assert.Equal(domain.Domain.Name, domain.Domain.RegistrarRef));
        Assert.All(seen, domain => Assert.Equal(new DateTimeOffset(2027, 3, 4, 0, 0, 0, TimeSpan.Zero), domain.ExpiresAt));
        Assert.Equal(2, server.Count("GET_DOMAINS_BY_EXPIREDATE"));
    }

    /// <summary>The range covers a recently expired domain and the longest registration.</summary>
    [Fact]
    public async Task List_FirstPage_AsksForTheRangeAroundToday()
    {
        var (server, list) = Over(40, "a.example");

        await list.ListAsync(new RegistrarDomainListContext(OpenSrsHarness.Connection(), null), CancellationToken.None);

        var attributes = server.Requests.Single().Attributes;
        Assert.Equal("2029-05-11", attributes.Text("exp_from"));
        Assert.Equal("2040-06-16", attributes.Text("exp_to"));
        Assert.Equal("1", attributes.Text("page"));
    }

    /// <summary>An account that holds nothing gets an empty last page.</summary>
    [Fact]
    public async Task List_NoDomains_ReturnsAnEmptyLastPage()
    {
        var (_, list) = Over(40);

        var result = await list.ListAsync(
            new RegistrarDomainListContext(OpenSrsHarness.Connection(), null),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value!.Domains);
        Assert.Null(result.Value.NextCursor);
    }

    /// <summary>A cursor the plugin never wrote is refused and nothing is sent.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task List_ForeignCursor_IsRefusedWithoutACall(string cursor)
    {
        var (server, list) = Over(40, "a.example");

        var result = await list.ListAsync(
            new RegistrarDomainListContext(OpenSrsHarness.Connection(), cursor),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Empty(server.Requests);
    }

    /// <summary>An account without a key is refused and nothing is sent.</summary>
    [Fact]
    public async Task List_AccountWithoutKey_IsAccessDenied()
    {
        var (server, list) = Over(40, "a.example");

        var result = await list.ListAsync(
            new RegistrarDomainListContext(OpenSrsHarness.Connection(key: null), null),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(server.Requests);
    }

    /// <summary>An answer that lacks the paging flag throws, so a page is never taken for the last one.</summary>
    [Fact]
    public async Task List_AnswerWithoutRemainder_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "GET_DOMAINS_BY_EXPIREDATE"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, OpenSrsAssoc.Empty))
            : null;

        await Assert.ThrowsAnyAsync<Exception>(() => harness.Plugin.ListDomainsAsync(
            new RegistrarDomainListContext(OpenSrsHarness.Connection(), null),
            CancellationToken.None));
    }

    /// <summary>An entry with an unreadable date throws instead of being dropped.</summary>
    [Fact]
    public async Task List_EntryWithBadDate_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var entry = OpenSrsAssoc.Empty
            .With("name", "a.example")
            .With("expiredate", "soon");
        var attributes = OpenSrsAssoc.Empty
            .With("exp_domains", new OpenSrsList([entry]))
            .With("remainder", "0");
        harness.Server.Override = request => request.Action == "GET_DOMAINS_BY_EXPIREDATE"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, attributes))
            : null;

        await Assert.ThrowsAnyAsync<Exception>(() => harness.Plugin.ListDomainsAsync(
            new RegistrarDomainListContext(OpenSrsHarness.Connection(), null),
            CancellationToken.None));
    }

    /// <summary>The plugin answers the checks of the SDK for the optional reads.</summary>
    [Fact]
    public async Task Plugin_OptionalReads_AnswerValues()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertOptionalReadsAnswerValuesAsync(
            harness.Plugin,
            OpenSrsHarness.DomainContext(),
            CancellationToken.None);
    }
}
