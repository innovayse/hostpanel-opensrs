using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>A domain in the model of the fake OpenSRS.</summary>
internal sealed class FakeDomain
{
    /// <summary>Gets or sets the name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets when the registration ends.</summary>
    public DateTimeOffset Expires { get; set; } = new(2027, 3, 4, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets or sets the automatic renewal flag.</summary>
    public bool AutoRenew { get; set; }

    /// <summary>Gets or sets the flag that lets the domain expire silently.</summary>
    public bool LetExpire { get; set; }

    /// <summary>Gets or sets the nameservers, in order.</summary>
    public List<string> Nameservers { get; set; } = ["ns1.example.test", "ns2.example.test"];

    /// <summary>Gets or sets the contacts of the domain by role (owner, admin, billing, tech) in the form of OpenSRS.</summary>
    public OpenSrsAssoc ContactSet { get; set; } = OpenSrsAssoc.Empty;

    /// <summary>Gets or sets a value that says the domain is locked.</summary>
    public bool Locked { get; set; } = true;

    /// <summary>Gets or sets a value that says the top level domain supports locking.</summary>
    public bool LockSupported { get; set; } = true;

    /// <summary>Gets or sets a value that says the lock can be changed now.</summary>
    public bool CanModifyLock { get; set; } = true;

    /// <summary>Gets or sets the state of WHOIS privacy: enabled, disabled, enabling or disabling.</summary>
    public string Privacy { get; set; } = "disabled";

    /// <summary>Gets or sets the authorization code. Synthetic.</summary>
    public string AuthCode { get; set; } = "SYNTH-AUTH-7Q2X";

    /// <summary>
    /// Gets or sets a value that says the domain uses the nameservers of the OpenSRS DNS service, so its zone is the one
    /// the world sees.
    /// </summary>
    public bool DnsServed { get; set; } = true;

    /// <summary>Gets or sets the records of the DNS zone, by type, in the form of OpenSRS.</summary>
    public OpenSrsAssoc DnsRecords { get; set; } = OpenSrsAssoc.Empty
        .With(
            "A",
            new OpenSrsList(
            [
                OpenSrsAssoc.Empty.With("subdomain", string.Empty).With("ip_address", "192.0.2.10"),
                OpenSrsAssoc.Empty.With("subdomain", "www").With("ip_address", "192.0.2.10"),
            ]))
        .With(
            "MX",
            new OpenSrsList(
            [
                OpenSrsAssoc.Empty
                    .With("priority", "10")
                    .With("subdomain", string.Empty)
                    .With("hostname", "mail.example.test"),
            ]))
        .With(
            "TXT",
            new OpenSrsList(
            [
                OpenSrsAssoc.Empty.With("subdomain", string.Empty).With("text", "v=spf1 -all"),
            ]));
}
