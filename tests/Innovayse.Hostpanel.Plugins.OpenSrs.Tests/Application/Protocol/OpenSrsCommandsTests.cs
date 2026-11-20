using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Protocol;

/// <summary>
/// The commands the plugin builds carry what OpenSRS expects, named the way the API reference names it.
/// </summary>
public sealed class OpenSrsCommandsTests
{
    /// <summary>The domain every test uses.</summary>
    private static readonly OpenSrsDomainName Name = OpenSrsDomainName.Parse("example.com")!;

    /// <summary>
    /// A registration carries the period, the flags, the nameservers numbered from 1 and the contact for three roles.
    /// </summary>
    [Fact]
    public void Register_WithNameservers_CarriesWhatTheReferenceAsks()
    {
        var contact = OpenSrsAssoc.Empty.With("first_name", "Example");

        var command = OpenSrsCommands.Register(
            Name,
            2,
            true,
            false,
            ["ns1.example.test", "ns2.example.test"],
            contact,
            "profileuser",
            "profilepassword");

        Assert.Equal(OpenSrsAction.SwRegister, command.Action);
        var attributes = command.Attributes!;
        Assert.Equal("example.com", attributes.Text("domain"));
        Assert.Equal("new", attributes.Text("reg_type"));
        Assert.Equal("2", attributes.Text("period"));
        Assert.Equal("process", attributes.Text("handle"));
        Assert.Equal("0", attributes.Text("auto_renew"));
        Assert.Equal("1", attributes.Text("f_whois_privacy"));
        Assert.Equal("1", attributes.Text("custom_nameservers"));
        Assert.Equal("0", attributes.Text("custom_tech_contact"));
        var servers = attributes.List("nameserver_list")!.Items.Cast<OpenSrsAssoc>().ToList();
        Assert.Equal("1", servers[0].Text("sortorder"));
        Assert.Equal("2", servers[1].Text("sortorder"));
        var set = attributes.Assoc("contact_set")!;
        Assert.NotNull(set.Assoc("owner"));
        Assert.NotNull(set.Assoc("admin"));
        Assert.NotNull(set.Assoc("billing"));
    }

    /// <summary>A registration without nameservers uses the reseller's own and sends no list.</summary>
    [Fact]
    public void Register_WithoutNameservers_UsesTheResellersOwn()
    {
        var command = OpenSrsCommands.Register(
            Name,
            1,
            false,
            false,
            [],
            OpenSrsAssoc.Empty,
            "profileuser",
            "profilepassword");

        Assert.Equal("0", command.Attributes!.Text("custom_nameservers"));
        Assert.Null(command.Attributes.Get("nameserver_list"));
    }

    /// <summary>A transfer in carries the authorization code, and applies the contact when it completes.</summary>
    [Fact]
    public void Transfer_WithTheCode_CarriesTheAuthorizationCode()
    {
        var command = OpenSrsCommands.Transfer(
            Name,
            "SYNTH-CODE",
            false,
            OpenSrsAssoc.Empty,
            "profileuser",
            "profilepassword");

        Assert.Equal("transfer", command.Attributes!.Text("reg_type"));
        Assert.Equal("SYNTH-CODE", command.Attributes.Text("auth_info"));
        Assert.Equal("1", command.Attributes.Text("change_contact"));
    }

    /// <summary>A renewal names the expiry year the registry holds and the number of years.</summary>
    [Fact]
    public void Renew_WithTheYear_NamesTheExpiryYear()
    {
        var command = OpenSrsCommands.Renew(Name, 3, true, 2027);

        Assert.Equal("2027", command.Attributes!.Text("currentexpirationyear"));
        Assert.Equal("3", command.Attributes.Text("period"));
        Assert.Equal("1", command.Attributes.Text("auto_renew"));
    }

    /// <summary>Every change affects the one domain only.</summary>
    [Fact]
    public void Modifications_Built_AffectOneDomainOnly()
    {
        var commands = new[]
        {
            OpenSrsCommands.SetLock(Name, true),
            OpenSrsCommands.SetExpireAction(Name, true, false),
            OpenSrsCommands.SetWhoisPrivacy(Name, true),
            OpenSrsCommands.SetContact(Name, OpenSrsAssoc.Empty),
        };

        Assert.All(commands, command =>
        {
            Assert.Equal(OpenSrsAction.Modify, command.Action);
            Assert.Equal("0", command.Attributes!.Text("affect_domains"));
        });
    }

    /// <summary>A contact change also applies to the administrative and billing contacts.</summary>
    [Fact]
    public void SetContact_Built_AppliesToAdminAndBilling()
    {
        var command = OpenSrsCommands.SetContact(Name, OpenSrsAssoc.Empty);

        var set = command.Attributes!.Assoc("contact_set")!;
        var also = set.List("also_apply_to")!.Items.Cast<OpenSrsScalar>().Select(scalar => scalar.Text).ToList();
        Assert.Equal(new[] { "admin", "billing" }, also);
    }

    /// <summary>The nameserver replacement lists the servers in order.</summary>
    [Fact]
    public void AssignNameservers_TwoServers_ListsTheServers()
    {
        var command = OpenSrsCommands.AssignNameservers(Name, ["ns1.example.test", "ns2.example.test"]);

        Assert.Equal("assign", command.Attributes!.Text("op_type"));
        Assert.Equal(2, command.Attributes.List("assign_ns")!.Items.Count);
    }

    /// <summary>The read of a zone names the domain only.</summary>
    [Fact]
    public void GetDnsZone_Built_NamesTheDomainOnly()
    {
        var command = OpenSrsCommands.GetDnsZone(Name);

        Assert.Equal(OpenSrsAction.GetDnsZone, command.Action);
        Assert.Equal(OpenSrsObject.Domain, command.Target);
        Assert.Equal("example.com", command.Attributes!.Text("domain"));
        Assert.Single(command.Attributes.Items);
    }

    /// <summary>The write of a zone carries the domain and the records of the whole zone.</summary>
    [Fact]
    public void SetDnsZone_Built_CarriesTheRecords()
    {
        var records = OpenSrsAssoc.Empty.With("A", new OpenSrsList([]));

        var command = OpenSrsCommands.SetDnsZone(Name, records);

        Assert.Equal(OpenSrsAction.SetDnsZone, command.Action);
        Assert.Equal("example.com", command.Attributes!.Text("domain"));
        Assert.Same(records, command.Attributes.Assoc("records"));
    }

    /// <summary>The commands of the zone and of the order list are named the way the reference writes them.</summary>
    [Fact]
    public void WireNames_ZoneAndOrderCommands_AreTheNamesOfTheReference()
    {
        Assert.Equal("GET_DNS_ZONE", OpenSrsWireNames.For(OpenSrsAction.GetDnsZone));
        Assert.Equal("SET_DNS_ZONE", OpenSrsWireNames.For(OpenSrsAction.SetDnsZone));
        Assert.Equal("GET_ORDERS_BY_DOMAIN", OpenSrsWireNames.For(OpenSrsAction.GetOrdersByDomain));
    }

    /// <summary>The balance read takes no attributes.</summary>
    [Fact]
    public void Balance_Built_HasNoAttributes()
    {
        Assert.Null(OpenSrsCommands.Balance().Attributes);
    }
}
