using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>
/// The records of the DNS zone: read, add, update and delete, over a zone OpenSRS replaces as a whole on every write.
/// </summary>
public sealed class OpenSrsDnsRecordsTests
{
    /// <summary>The record the zone of the fake holds for the www name.</summary>
    private static readonly RegistrarDnsRecord Www = new(null, RegistrarDnsRecordType.A, "www", "192.0.2.10", 300, null);

    /// <summary>A record the zone of the fake does not hold.</summary>
    private static readonly RegistrarDnsRecord Blog = new(
        null,
        RegistrarDnsRecordType.Cname,
        "blog",
        "www.example.test",
        300,
        null);

    /// <summary>Reads the records of the zone the fake holds.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The records.</returns>
    private static async Task<IReadOnlyList<RegistrarDnsRecord>> ZoneOfAsync(OpenSrsHarness harness)
    {
        var result = await harness.Plugin.GetDnsRecordsAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);
        return result.Value ?? [];
    }

    /// <summary>The zone is listed by type, the zone itself as <c>@</c>, and with no TTL because OpenSRS keeps none.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_HeldDomain_ListsTheZone()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.GetDnsRecordsAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[]
            {
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "@", "192.0.2.10", 0, null),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.10", 0, null),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 0, 10),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "v=spf1 -all", 0, null),
            },
            result.Value);
        Assert.Equal(1, harness.Server.Count("GET_DNS_ZONE"));
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>A zone that holds a record type the plugin does not represent is never read, so it is never rewritten.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_ZoneWithAnUnknownRecordType_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var zone = harness.Server.Find(OpenSrsHarness.Held)!;
        zone.DnsRecords = zone.DnsRecords.With(
            "CAA",
            new OpenSrsList([OpenSrsAssoc.Empty.With("subdomain", string.Empty).With("value", "0 issue letsencrypt.org")]));

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.GetDnsRecordsAsync(OpenSrsHarness.DomainContext(), CancellationToken.None));
    }

    /// <summary>A zone with a record that lacks a field of its type throws instead of reading a partial zone.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_RecordWithoutItsValue_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.DnsRecords = OpenSrsAssoc.Empty.With(
            "A",
            new OpenSrsList([OpenSrsAssoc.Empty.With("subdomain", "www")]));

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.GetDnsRecordsAsync(OpenSrsHarness.DomainContext(), CancellationToken.None));
    }

    /// <summary>A zone with no records at all lists as empty.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_EmptyZone_ListsNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.DnsRecords = OpenSrsAssoc.Empty;

        var result = await harness.Plugin.GetDnsRecordsAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value!);
    }

    /// <summary>Adding a record writes the whole zone with the new record in it, and keeps what was there.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_NewRecord_WritesTheWholeZone()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Blog),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var zone = await ZoneOfAsync(harness);
        Assert.Equal(5, zone.Count);
        Assert.Contains(zone, record => OpenSrsDnsZone.Matches(record, Blog));
        Assert.Contains(zone, record => record.Type == RegistrarDnsRecordType.Mx);
        Assert.Equal(1, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>The apex is written as an empty name, which is how OpenSRS names the zone itself.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_ApexRecord_IsWrittenWithAnEmptyName()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var apex = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Aaaa, "@", "2001:db8::1", 300, null);

        await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), apex),
            CancellationToken.None);

        var written = harness.Server.Find(OpenSrsHarness.Held)!.DnsRecords.List("AAAA")!.Items.Cast<OpenSrsAssoc>().Single();
        Assert.Equal(string.Empty, written.Text("subdomain"));
        Assert.Equal("2001:db8::1", written.Text("ipv6_address"));
    }

    /// <summary>A mail exchanger and a service locator keep their priority, weight and port through a write.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_MailAndServiceRecords_KeepTheirNumbers()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "backup.example.test", 300, 20);
        var service = new RegistrarDnsRecord(
            null,
            RegistrarDnsRecordType.Srv,
            "_sip._tcp",
            "5 5060 sip.example.test",
            300,
            10);

        await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), mail),
            CancellationToken.None);
        await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), service),
            CancellationToken.None);

        var records = harness.Server.Find(OpenSrsHarness.Held)!.DnsRecords;
        var written = records.List("SRV")!.Items.Cast<OpenSrsAssoc>().Single();
        Assert.Equal("10", written.Text("priority"));
        Assert.Equal("5", written.Text("weight"));
        Assert.Equal("5060", written.Text("port"));
        Assert.Equal("sip.example.test", written.Text("hostname"));
        Assert.Equal(2, records.List("MX")!.Items.Count);
        var zone = await ZoneOfAsync(harness);
        Assert.Contains(zone, record => OpenSrsDnsZone.Matches(record, service));
    }

    /// <summary>A record the zone already holds is already applied, and nothing is written.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_RecordThatIsThere_IsAlreadyApplied()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Www with { Host = "WWW" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>A record whose value does not fit its type is refused before OpenSRS is asked anything.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_MailRecordWithoutPriority_IsRefusedWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, null);

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), mail),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A service locator whose value is not weight, port and target is refused.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_ServiceRecordWithAMalformedValue_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var service = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.test", 300, 10);

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), service),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A text with a character XML cannot carry is refused before it is sent.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_TextWithAControlCharacter_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var text = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "bad\u0001text", 300, null);

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), text),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A delegation record is a type OpenSRS keeps no list for, so it is not supported and nothing is sent.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_DelegationRecord_IsNotSupported()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var delegation = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Ns, "sub", "ns1.example.test", 300, null);

        var added = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), delegation),
            CancellationToken.None);
        var updated = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                OpenSrsHarness.Connection(),
                OpenSrsHarness.Domain(),
                delegation,
                delegation with { Value = "ns2.example.test" }),
            CancellationToken.None);
        var deleted = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), delegation),
            CancellationToken.None);

        Assert.All(
            new[] { added.Outcome, updated.Outcome, deleted.Outcome },
            outcome => Assert.Equal(PanelOperationOutcome.NotSupported, outcome));
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A domain that does not use the OpenSRS nameservers would take the change and show nothing of it, so the change is
    /// refused and the zone is not written.
    /// </summary>
    [Fact]
    public async Task AddDnsRecordAsync_DomainNotServedByOpenSrs_IsRefusedAndNothingIsWritten()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.DnsServed = false;

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Blog),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>Updating replaces the record in place and leaves the others.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordThatIsThere_ReplacesIt()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var updated = Www with { Value = "192.0.2.20" };

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Www, updated),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var zone = await ZoneOfAsync(harness);
        Assert.Equal(4, zone.Count);
        Assert.Contains(zone, record => OpenSrsDnsZone.Matches(record, updated));
        Assert.DoesNotContain(zone, record => OpenSrsDnsZone.Matches(record, Www));
    }

    /// <summary>An update of a record that is in neither form is not found.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordThatIsNotThere_IsNotFound()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                OpenSrsHarness.Connection(),
                OpenSrsHarness.Domain(),
                Blog,
                Blog with { Value = "other.example.test" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>An update refused for an invalid new content sends nothing.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_BlankNewValue_IsRefusedWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                OpenSrsHarness.Connection(),
                OpenSrsHarness.Domain(),
                Www,
                Www with { Value = "  " }),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>Deleting removes the record and keeps the rest of the zone.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_RecordThatIsThere_RemovesOnlyIt()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Www),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var zone = await ZoneOfAsync(harness);
        Assert.Equal(3, zone.Count);
        Assert.DoesNotContain(zone, record => OpenSrsDnsZone.Matches(record, Www));
    }

    /// <summary>Deleting the last record of a type leaves a zone the fake still reads.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_EveryRecord_LeavesAnEmptyZone()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        foreach (var record in await ZoneOfAsync(harness))
        {
            await harness.Plugin.DeleteDnsRecordAsync(
                new RegistrarDnsRecordRemovalContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), record),
                CancellationToken.None);
        }

        Assert.Empty(await ZoneOfAsync(harness));
    }

    /// <summary>A record that is gone is already applied, and nothing is written.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_RecordThatIsGone_IsAlreadyApplied()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Blog),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>The operations on a domain the reseller does not hold are not found.</summary>
    [Fact]
    public async Task DnsOperations_OnAnUnknownDomain_AreNotFound()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var connection = OpenSrsHarness.Connection();
        var domain = OpenSrsHarness.Domain("missing.example");

        var outcomes = new[]
        {
            (await harness.Plugin.GetDnsRecordsAsync(new RegistrarDomainContext(connection, domain), CancellationToken.None))
                .Outcome,
            (await harness.Plugin.AddDnsRecordAsync(
                new RegistrarDnsRecordContext(connection, domain, Blog),
                CancellationToken.None)).Outcome,
            (await harness.Plugin.DeleteDnsRecordAsync(
                new RegistrarDnsRecordRemovalContext(connection, domain, Blog),
                CancellationToken.None)).Outcome,
        };

        Assert.All(outcomes, outcome => Assert.Equal(PanelOperationOutcome.NotFound, outcome));
        Assert.Equal(0, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>The SDK check: adding the same record again ends in the same state and answers a success.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_CalledRepeatedly_AddsOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Blog));

        Assert.Equal(1, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>The SDK check: repeating an update changes the zone once.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_CalledRepeatedly_UpdatesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordUpdateContext(
                OpenSrsHarness.Connection(),
                OpenSrsHarness.Domain(),
                Www,
                Www with { Value = "192.0.2.20" }));

        Assert.Equal(1, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>The SDK check: repeating a delete changes the zone once.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_CalledRepeatedly_DeletesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordRemovalContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Www));

        Assert.Equal(1, harness.Server.Count("SET_DNS_ZONE"));
    }

    /// <summary>An answer to the zone write that is not plain success throws, so the host retries.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_WriteAnsweredWithAnUnlistedCode_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "SET_DNS_ZONE"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(465, false, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.AddDnsRecordAsync(
                new RegistrarDnsRecordContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), Blog),
                CancellationToken.None));
    }
}
