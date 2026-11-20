using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>Finding out whether the reseller holds a domain, and what OpenSRS reports about it.</summary>
public sealed class OpenSrsDirectoryTests
{
    /// <summary>The domain every test asks about.</summary>
    private static readonly OpenSrsDomainName Name = OpenSrsDomainName.Parse(OpenSrsHarness.Held)!;

    /// <summary>Builds the directory over a fake OpenSRS.</summary>
    /// <param name="server">The fake OpenSRS.</param>
    /// <returns>The directory.</returns>
    private static OpenSrsDirectory DirectoryOver(FakeOpenSrsServer server)
    {
        return new OpenSrsDirectory(OpenSrsHarness.Api(server));
    }

    /// <summary>A domain the reseller holds is found, with what OpenSRS reports about it.</summary>
    [Fact]
    public async Task FindAsync_HeldDomain_ReturnsWhatOpenSrsReports()
    {
        var server = OpenSrsHarness.WithHeldDomain().Server;

        var info = await DirectoryOver(server)
            .FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None);

        Assert.NotNull(info);
        Assert.True(info.IsSponsored);
        Assert.Equal(server.Find(OpenSrsHarness.Held)!.Nameservers, info.Nameservers);
        Assert.Equal(server.Find(OpenSrsHarness.Held)!.Expires, info.ExpiresAt);
    }

    /// <summary>A domain another reseller holds is not the reseller's.</summary>
    [Fact]
    public async Task FindAsync_DomainOfAnotherReseller_ReturnsNull()
    {
        var server = new FakeOpenSrsServer();
        server.TakenElsewhere.Add(OpenSrsHarness.Held);

        var info = await DirectoryOver(server)
            .FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None);

        Assert.Null(info);
    }

    /// <summary>A domain OpenSRS does not know for the reseller (480) is not held.</summary>
    [Fact]
    public async Task FindAsync_UnknownDomain_ReturnsNull()
    {
        var info = await DirectoryOver(new FakeOpenSrsServer())
            .FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None);

        Assert.Null(info);
    }

    /// <summary>A top level domain OpenSRS does not service (701) is not held.</summary>
    [Fact]
    public async Task FindAsync_TopLevelDomainNotServiced_ReturnsNull()
    {
        var server = new FakeOpenSrsServer
        {
            Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(701, false, null)),
        };

        var info = await DirectoryOver(server)
            .FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None);

        Assert.Null(info);
    }

    /// <summary>The generic invalid data code (465) is never taken for "not held": the call throws.</summary>
    [Fact]
    public async Task FindAsync_InvalidDataCode_Throws()
    {
        var server = new FakeOpenSrsServer
        {
            Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(465, false, null)),
        };

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => DirectoryOver(server).FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }

    /// <summary>A success that does not say whether the domain is the reseller's throws, never answers "not held".</summary>
    [Fact]
    public async Task FindAsync_SuccessWithoutTheSponsoringFlag_ThrowsAsIncomplete()
    {
        var server = new FakeOpenSrsServer
        {
            Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, OpenSrsAssoc.Empty)),
        };

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => DirectoryOver(server).FindAsync(OpenSrsHarness.ResolvedConnection(), Name, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }
}
