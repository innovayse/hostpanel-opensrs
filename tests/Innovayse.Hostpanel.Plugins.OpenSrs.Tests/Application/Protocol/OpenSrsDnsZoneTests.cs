using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Protocol;

/// <summary>The zone OpenSRS hosts: read from an answer, compared record by record, written back whole.</summary>
public sealed class OpenSrsDnsZoneTests
{
    /// <summary>An address record, the base of the comparisons.</summary>
    private static readonly RegistrarDnsRecord Address = new(
        "rec-1",
        RegistrarDnsRecordType.A,
        "WWW",
        "192.0.2.10",
        300,
        null);

    /// <summary>Builds the answer to a zone read.</summary>
    /// <param name="records">The <c>records</c> item, or <see langword="null"/> to leave it out.</param>
    /// <param name="served">The value of the flag that says who serves the zone, or <see langword="null"/> to leave it out.</param>
    /// <param name="code">The response code.</param>
    /// <returns>The answer.</returns>
    private static OpenSrsReply Answer(OpenSrsValue? records, string? served = "1", int code = 200)
    {
        var attributes = OpenSrsAssoc.Empty;
        if (served is not null)
        {
            attributes = attributes.With("nameservers_ok", served);
        }

        if (records is not null)
        {
            attributes = attributes.With("records", records);
        }

        return new OpenSrsReply(true, code, attributes);
    }

    /// <summary>Builds the list of records of one type.</summary>
    /// <param name="items">The records as OpenSRS lists them.</param>
    /// <returns>The list.</returns>
    private static OpenSrsList ListOf(params OpenSrsAssoc[] items)
    {
        return new OpenSrsList(items);
    }

    /// <summary>Two records agree when type, host and value do, whatever the case, the final dot, the TTL and the id.</summary>
    [Fact]
    public void Matches_SameRecordInAnotherForm_IsTheSameRecord()
    {
        var other = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", " 192.0.2.10 ", 3600, null);

        Assert.True(OpenSrsDnsZone.Matches(Address, other));
    }

    /// <summary>The empty name and <c>@</c> both name the zone itself.</summary>
    [Fact]
    public void Matches_EmptyHostAndApexHost_AreTheSameHost()
    {
        var apex = Address with { Host = "@" };

        Assert.True(OpenSrsDnsZone.Matches(apex, apex with { Host = string.Empty }));
    }

    /// <summary>A name is compared without its final dot and without regard to case, a text exactly.</summary>
    [Fact]
    public void Matches_TargetNameWithAFinalDot_IsTheSameTargetButTextIsExact()
    {
        var alias = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Cname, "blog", "Www.Example.Test.", 300, null);
        var text = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "Hello", 300, null);

        Assert.True(OpenSrsDnsZone.Matches(alias, alias with { Value = "www.example.test" }));
        Assert.False(OpenSrsDnsZone.Matches(text, text with { Value = "hello" }));
    }

    /// <summary>A different type, host or value is another record.</summary>
    [Fact]
    public void Matches_DifferentTypeHostOrValue_IsAnotherRecord()
    {
        Assert.False(OpenSrsDnsZone.Matches(Address, Address with { Type = RegistrarDnsRecordType.Aaaa }));
        Assert.False(OpenSrsDnsZone.Matches(Address, Address with { Host = "api" }));
        Assert.False(OpenSrsDnsZone.Matches(Address, Address with { Value = "192.0.2.11" }));
    }

    /// <summary>The priority tells two mail exchangers apart, and an address record has none to compare.</summary>
    [Fact]
    public void Matches_MailExchangersWithAnotherPriority_AreAnotherRecord()
    {
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);

        Assert.False(OpenSrsDnsZone.Matches(mail, mail with { Priority = 20 }));
        Assert.True(OpenSrsDnsZone.Matches(Address, Address with { Priority = 5 }));
    }

    /// <summary>Every type OpenSRS keeps is supported, and a delegation is not.</summary>
    [Fact]
    public void IsSupported_Types_AreTheOnesOpenSrsKeeps()
    {
        Assert.All(
            new[]
            {
                RegistrarDnsRecordType.A,
                RegistrarDnsRecordType.Aaaa,
                RegistrarDnsRecordType.Cname,
                RegistrarDnsRecordType.Mx,
                RegistrarDnsRecordType.Srv,
                RegistrarDnsRecordType.Txt,
            },
            type => Assert.True(OpenSrsDnsZone.IsSupported(type)));
        Assert.False(OpenSrsDnsZone.IsSupported(RegistrarDnsRecordType.Ns));
    }

    /// <summary>A record is writable when its value fits its type.</summary>
    [Fact]
    public void IsWritable_RecordThatFitsItsType_IsTrue()
    {
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);
        var service = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip._tcp", "5 5060 sip.example.test", 300, 1);

        Assert.True(OpenSrsDnsZone.IsWritable(Address));
        Assert.True(OpenSrsDnsZone.IsWritable(mail));
        Assert.True(OpenSrsDnsZone.IsWritable(service));
    }

    /// <summary>A blank value, a missing or surplus priority and an out of range priority are not writable.</summary>
    [Fact]
    public void IsWritable_RecordThatDoesNotFitItsType_IsFalse()
    {
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);

        Assert.False(OpenSrsDnsZone.IsWritable(Address with { Value = " " }));
        Assert.False(OpenSrsDnsZone.IsWritable(Address with { Priority = 10 }));
        Assert.False(OpenSrsDnsZone.IsWritable(mail with { Priority = null }));
        Assert.False(OpenSrsDnsZone.IsWritable(mail with { Priority = 65536 }));
        Assert.False(OpenSrsDnsZone.IsWritable(mail with { Priority = -1 }));
        Assert.False(OpenSrsDnsZone.IsWritable(Address with { Type = RegistrarDnsRecordType.Ns }));
    }

    /// <summary>A priority of zero on a type that takes none means "no priority", so the record is still writable.</summary>
    [Theory]
    [InlineData(RegistrarDnsRecordType.A, "192.0.2.1")]
    [InlineData(RegistrarDnsRecordType.Aaaa, "2001:db8::1")]
    [InlineData(RegistrarDnsRecordType.Cname, "target.example.test")]
    [InlineData(RegistrarDnsRecordType.Txt, "v=spf1 -all")]
    public void IsWritable_ZeroPriorityOnATypeWithoutPriority_IsTrue(RegistrarDnsRecordType type, string value)
    {
        var record = new RegistrarDnsRecord(null, type, "www", value, 300, 0);

        Assert.True(OpenSrsDnsZone.IsWritable(record));
    }

    /// <summary>A service locator whose weight or port is out of range or not a number is not writable.</summary>
    [Fact]
    public void IsWritable_ServiceRecordWithABadWeightOrPort_IsFalse()
    {
        var service = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip._tcp", "5 5060 sip.example.test", 300, 1);

        Assert.False(OpenSrsDnsZone.IsWritable(service with { Value = "x 5060 sip.example.test" }));
        Assert.False(OpenSrsDnsZone.IsWritable(service with { Value = "5 70000 sip.example.test" }));
        Assert.False(OpenSrsDnsZone.IsWritable(service with { Value = "5 5060" }));
    }

    /// <summary>The records are written grouped by type, the zone itself as an empty name.</summary>
    [Fact]
    public void ToAttribute_Records_AreGroupedByType()
    {
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);

        var attribute = OpenSrsDnsZone.ToAttribute([Address, mail, Address with { Host = "@" }]);

        Assert.NotNull(attribute);
        var addresses = attribute.List("A")!.Items.Cast<OpenSrsAssoc>().ToList();
        Assert.Equal(2, addresses.Count);
        Assert.Equal("www", addresses[0].Text("subdomain"));
        Assert.Equal(string.Empty, addresses[1].Text("subdomain"));
        Assert.Equal("192.0.2.10", addresses[0].Text("ip_address"));
        var mailItem = attribute.List("MX")!.Items.Cast<OpenSrsAssoc>().Single();
        Assert.Equal("10", mailItem.Text("priority"));
        Assert.Equal("mail.example.test", mailItem.Text("hostname"));
        Assert.Null(attribute.Get("TXT"));
    }

    /// <summary>A zone with no records is written as an empty attribute.</summary>
    [Fact]
    public void ToAttribute_NoRecords_IsAnEmptyAttribute()
    {
        var attribute = OpenSrsDnsZone.ToAttribute([]);

        Assert.NotNull(attribute);
        Assert.Empty(attribute.Items);
    }

    /// <summary>One record that cannot be written makes the whole zone unwritable, so nothing is half written.</summary>
    [Fact]
    public void ToAttribute_ARecordThatCannotBeWritten_IsNull()
    {
        Assert.Null(OpenSrsDnsZone.ToAttribute([Address, Address with { Value = string.Empty }]));
    }

    /// <summary>An answer with every supported type is read in the order of the types, with a zero TTL.</summary>
    [Fact]
    public void From_ZoneOfEveryType_ReadsEveryRecord()
    {
        var records = OpenSrsAssoc.Empty
            .With("TXT", ListOf(OpenSrsAssoc.Empty.With("subdomain", string.Empty).With("text", "v=spf1 -all")))
            .With("A", ListOf(OpenSrsAssoc.Empty.With("subdomain", "www").With("ip_address", "192.0.2.10")))
            .With("AAAA", ListOf(OpenSrsAssoc.Empty.With("subdomain", "www").With("ipv6_address", "2001:db8::1")))
            .With("CNAME", ListOf(OpenSrsAssoc.Empty.With("subdomain", "blog").With("hostname", "www.example.test")))
            .With(
                "MX",
                ListOf(OpenSrsAssoc.Empty.With("priority", "10").With("subdomain", string.Empty).With("hostname", "mx.example.test")))
            .With(
                "SRV",
                ListOf(
                    OpenSrsAssoc.Empty
                        .With("priority", "1")
                        .With("weight", "5")
                        .With("port", "5060")
                        .With("subdomain", "_sip._tcp")
                        .With("hostname", "sip.example.test")));

        var zone = OpenSrsDnsZone.From(Answer(records));

        Assert.NotNull(zone);
        Assert.True(zone.ServedByOpenSrs);
        Assert.Equal(
            new[]
            {
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.10", 0, null),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Aaaa, "www", "2001:db8::1", 0, null),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Cname, "blog", "www.example.test", 0, null),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx.example.test", 0, 10),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip._tcp", "5 5060 sip.example.test", 0, 1),
                new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "v=spf1 -all", 0, null),
            },
            zone.Records);
    }

    /// <summary>The flag that says the zone is not served by OpenSRS is read as such.</summary>
    [Fact]
    public void From_ZoneNotServedByOpenSrs_SaysSo()
    {
        var zone = OpenSrsDnsZone.From(Answer(OpenSrsAssoc.Empty, served: "0"));

        Assert.NotNull(zone);
        Assert.False(zone.ServedByOpenSrs);
    }

    /// <summary>An empty array of records is an empty zone.</summary>
    [Fact]
    public void From_EmptyArray_IsAnEmptyZone()
    {
        var zone = OpenSrsDnsZone.From(Answer(new OpenSrsList([])));

        Assert.NotNull(zone);
        Assert.Empty(zone.Records);
    }

    /// <summary>
    /// An answer that is not a success, lacks the records or the flag, holds a type the plugin does not represent, or
    /// holds a record that lacks a field is not a zone, so no write is ever built from it.
    /// </summary>
    /// <param name="fault">Which fault the answer has.</param>
    [Theory]
    [InlineData("failure")]
    [InlineData("no-records")]
    [InlineData("no-flag")]
    [InlineData("bad-flag")]
    [InlineData("unknown-type")]
    [InlineData("scalar-records")]
    [InlineData("type-not-a-list")]
    [InlineData("item-not-an-assoc")]
    [InlineData("a-without-address")]
    [InlineData("mx-without-priority")]
    [InlineData("mx-with-a-bad-priority")]
    [InlineData("srv-without-port")]
    public void From_AnswerThatIsNotACompleteZone_IsNull(string fault)
    {
        var address = OpenSrsAssoc.Empty.With("subdomain", "www").With("ip_address", "192.0.2.10");
        var reply = fault switch
        {
            "failure" => new OpenSrsReply(false, 465, OpenSrsAssoc.Empty),
            "no-records" => Answer(null),
            "no-flag" => Answer(OpenSrsAssoc.Empty, served: null),
            "bad-flag" => Answer(OpenSrsAssoc.Empty, served: "maybe"),
            "unknown-type" => Answer(OpenSrsAssoc.Empty.With("CAA", ListOf(address))),
            "scalar-records" => Answer(new OpenSrsScalar("x")),
            "type-not-a-list" => Answer(OpenSrsAssoc.Empty.With("A", new OpenSrsScalar("x"))),
            "item-not-an-assoc" => Answer(OpenSrsAssoc.Empty.With("A", new OpenSrsList([new OpenSrsScalar("x")]))),
            "a-without-address" => Answer(OpenSrsAssoc.Empty.With("A", ListOf(OpenSrsAssoc.Empty.With("subdomain", "www")))),
            "mx-without-priority" => Answer(
                OpenSrsAssoc.Empty.With("MX", ListOf(OpenSrsAssoc.Empty.With("subdomain", "@").With("hostname", "m.example.test")))),
            "mx-with-a-bad-priority" => Answer(
                OpenSrsAssoc.Empty.With(
                    "MX",
                    ListOf(OpenSrsAssoc.Empty.With("priority", "-3").With("subdomain", "@").With("hostname", "m.example.test")))),
            _ => Answer(
                OpenSrsAssoc.Empty.With(
                    "SRV",
                    ListOf(
                        OpenSrsAssoc.Empty
                            .With("priority", "1")
                            .With("weight", "5")
                            .With("subdomain", "_sip._tcp")
                            .With("hostname", "sip.example.test")))),
        };

        Assert.Null(OpenSrsDnsZone.From(reply));
    }

    /// <summary>A zone prints its type only, because it can name hosts of a client.</summary>
    [Fact]
    public void ToString_Zone_PrintsOnlyTheTypeName()
    {
        var zone = OpenSrsDnsZone.From(Answer(OpenSrsAssoc.Empty))!;

        Assert.Equal(nameof(OpenSrsDnsZone), zone.ToString());
    }
}
