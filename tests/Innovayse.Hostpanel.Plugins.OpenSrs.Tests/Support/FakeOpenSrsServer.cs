using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// The fake OpenSRS: a small stateful model of the reseller account behind a fake HTTP handler. It checks the signature
/// the way OpenSRS does, answers the commands the plugin sends from the model and changes the model the way OpenSRS
/// would, so a repeated command meets the state the first one left. It uses the response codes of the published list.
/// </summary>
internal sealed class FakeOpenSrsServer : HttpMessageHandler
{
    /// <summary>The reseller user name the fake accepts.</summary>
    public const string Username = "example-reseller";

    /// <summary>The key the fake accepts. Synthetic; it cannot work anywhere.</summary>
    public const string Key = "synthetic-key-0123456789";

    /// <summary>The domains the reseller holds, by name.</summary>
    private readonly Dictionary<string, FakeDomain> _domains = new(StringComparer.Ordinal);

    /// <summary>Gets every command received, in order.</summary>
    public List<FakeRequest> Requests { get; } = [];

    /// <summary>Gets the names that are taken by another reseller.</summary>
    public HashSet<string> TakenElsewhere { get; } = [];

    /// <summary>Gets the names the fake reports as registry premium names.</summary>
    public HashSet<string> Premium { get; } = [];

    /// <summary>Gets the names the fake says cannot be transferred in.</summary>
    public HashSet<string> NotTransferable { get; } = [];

    /// <summary>Gets the state of the latest transfer by name; a name that is not there has no transfer.</summary>
    public Dictionary<string, string> TransferStatus { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the names the fake offers for a suggestion, with the status it gives each.</summary>
    public List<(string Name, string Status)> Suggestions { get; } = [];

    /// <summary>Gets or sets how many domains a page of the listing by expiry date holds.</summary>
    public int ListPageSize { get; set; } = 40;

    /// <summary>Gets the orders by name, oldest first.</summary>
    public Dictionary<string, List<FakeOrder>> Orders { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets how the fake answers a new registration.</summary>
    public FakeRegisterMode RegisterMode { get; set; } = FakeRegisterMode.Complete;

    /// <summary>Gets or sets the response code of a refused registration.</summary>
    public int RejectCode { get; set; } = 440;

    /// <summary>
    /// Gets or sets a hook that may answer a command instead of the model; <see langword="null"/> from the hook means
    /// the model answers.
    /// </summary>
    public Func<FakeRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>Adds a domain the reseller holds.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The domain, to be adjusted.</returns>
    public FakeDomain AddDomain(string name)
    {
        var sample = OpenSrsContactMapper.ToOpenSrs(OpenSrsHarness.SampleContact);
        var domain = new FakeDomain
        {
            Name = name,
            ContactSet = OpenSrsAssoc.Empty
                .With("owner", sample)
                .With("admin", sample)
                .With("billing", sample),
        };
        _domains[name] = domain;
        return domain;
    }

    /// <summary>Finds a domain the reseller holds.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The domain, or <see langword="null"/>.</returns>
    public FakeDomain? Find(string name)
    {
        return _domains.GetValueOrDefault(name);
    }

    /// <summary>Counts the commands received with an action.</summary>
    /// <param name="action">The action, for example <c>RENEW</c>.</param>
    /// <returns>How many came.</returns>
    public int Count(string action)
    {
        return Requests.Count(request => request.Action == action);
    }

    /// <summary>Answers a command from the model and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var document = XDocument.Parse(body);
        var top = (OpenSrsAssoc)FakeXml.Read(
            document.Root!.Element("body")!.Element("data_block")!.Elements().Single());
        var recorded = new FakeRequest(
            top.Text("action") ?? string.Empty,
            top.Text("object") ?? string.Empty,
            top.Assoc("attributes") ?? OpenSrsAssoc.Empty,
            request.Headers.GetValues("X-Username").Single(),
            request.Headers.GetValues("X-Signature").Single(),
            body,
            request.RequestUri!);
        Requests.Add(recorded);

        if (Override?.Invoke(recorded) is { } overridden)
        {
            return overridden;
        }

        var text = Authenticated(recorded) ? Handle(recorded) : Reply(410, false, null);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(text, Encoding.UTF8, "text/xml"),
        };
    }

    /// <summary>Builds the answer document of the fake.</summary>
    /// <param name="code">The response code.</param>
    /// <param name="success">Whether the command succeeded.</param>
    /// <param name="attributes">The attributes, or <see langword="null"/>.</param>
    /// <returns>The document.</returns>
    public static string Reply(int code, bool success, OpenSrsAssoc? attributes)
    {
        var message = OpenSrsAssoc.Empty
            .With("protocol", "XCP")
            .With("action", "REPLY")
            .With("object", "DOMAIN")
            .With("response_text", "Text of the fake, which the plugin must never read")
            .With("is_success", success ? "1" : "0")
            .With("response_code", code.ToString(CultureInfo.InvariantCulture));
        return FakeXml.Envelope(attributes is null ? message : message.With("attributes", attributes));
    }

    /// <summary>Checks the user name and the signature the way OpenSRS does.</summary>
    /// <param name="request">The command.</param>
    /// <returns><see langword="true"/> when both are right.</returns>
    private static bool Authenticated(FakeRequest request)
    {
        var inner = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(request.Body + Key))).ToLowerInvariant();
        var expected = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(inner + Key))).ToLowerInvariant();
        return request.Username == Username && request.Signature == expected;
    }

    /// <summary>Writes a flag.</summary>
    /// <param name="on">Whether it is on.</param>
    /// <returns>The scalar.</returns>
    private static OpenSrsScalar Flag(bool on)
    {
        return OpenSrsScalar.Flag(on);
    }

    /// <summary>Writes a date.</summary>
    /// <param name="moment">The moment.</param>
    /// <returns>The text in the form of OpenSRS.</returns>
    private static string Date(DateTimeOffset moment)
    {
        return moment.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>Answers a command from the model.</summary>
    /// <param name="request">The command.</param>
    /// <returns>The answer document.</returns>
    private string Handle(FakeRequest request)
    {
        var name = request.Attributes.Text("domain") ?? string.Empty;
        switch (request.Action)
        {
            case "LOOKUP":
                return Lookup(name);
            case "GET":
                return Get(name, request.Attributes.Text("type"));
            case "SW_REGISTER":
                return Register(name, request.Attributes);
            case "CHECK_TRANSFER":
                return CheckTransfer(name);
            case "CANCEL_TRANSFER":
                return CancelTransfer(name);
            case "RENEW":
                return Renew(name, request.Attributes);
            case "MODIFY":
                return Modify(name, request.Attributes);
            case "ADVANCED_UPDATE_NAMESERVERS":
                return AssignNameservers(name, request.Attributes);
            case "GET_BALANCE":
                return Reply(200, true, OpenSrsAssoc.Empty.With("balance", "9000.01").With("hold_balance", "0.00"));
            case "GET_ORDERS_BY_DOMAIN":
                return OrdersOf(name);
            case "GET_DOMAINS_BY_EXPIREDATE":
                return ListByExpiry(request.Attributes);
            case "NAME_SUGGEST":
                return Suggest();
            case "GET_DNS_ZONE":
                return GetDnsZone(name);
            case "SET_DNS_ZONE":
                return SetDnsZone(name, request.Attributes);
            default:
                return Reply(430, false, null);
        }
    }

    /// <summary>
    /// Answers the listing by expiry date. The fake does not filter by the range, so a test does not depend on the day it
    /// runs; the range is checked from the command the plugin sent.
    /// </summary>
    /// <param name="attributes">The attributes of the command.</param>
    /// <returns>The answer.</returns>
    private string ListByExpiry(OpenSrsAssoc attributes)
    {
        var page = int.Parse(attributes.Text("page") ?? "1", CultureInfo.InvariantCulture);
        var all = _domains.Values.OrderBy(domain => domain.Name, StringComparer.Ordinal).ToList();
        var items = all
            .Skip((page - 1) * ListPageSize)
            .Take(ListPageSize)
            .Select(domain => (OpenSrsValue)OpenSrsAssoc.Empty
                .With("name", domain.Name)
                .With("expiredate", domain.Expires.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .With("f_auto_renew", domain.AutoRenew ? "Y" : "N")
                .With("f_let_expire", domain.LetExpire ? "Y" : "N"))
            .ToList();
        var more = page * ListPageSize < all.Count;
        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty
                .With("exp_domains", new OpenSrsList(items))
                .With("page", page.ToString(CultureInfo.InvariantCulture))
                .With("total", all.Count.ToString(CultureInfo.InvariantCulture))
                .With("remainder", more ? "1" : "0"));
    }

    /// <summary>Answers a request for suggestions from the names the test set.</summary>
    /// <returns>The answer.</returns>
    private string Suggest()
    {
        var items = Suggestions
            .Select(entry => (OpenSrsValue)OpenSrsAssoc.Empty.With("domain", entry.Name).With("status", entry.Status))
            .ToList();
        var block = OpenSrsAssoc.Empty
            .With("count", items.Count.ToString(CultureInfo.InvariantCulture))
            .With("items", new OpenSrsList(items));
        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty.With("suggestion", block).With("is_search_completed", "1"));
    }

    /// <summary>Answers a lookup.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private string Lookup(string name)
    {
        if (name.EndsWith(".invalid", StringComparison.Ordinal))
        {
            return Reply(701, false, null);
        }

        var premium = Premium.Contains(name) ? OpenSrsAssoc.Empty.With("reason", "Premium Name") : OpenSrsAssoc.Empty;
        if (_domains.ContainsKey(name) || TakenElsewhere.Contains(name))
        {
            return Reply(211, true, premium.With("status", "taken"));
        }

        var holding = Orders.GetValueOrDefault(name)?.Any(order => order is { Status: "pending", HoldsName: true });
        if (holding == true)
        {
            return Reply(221, true, premium.With("status", "taken"));
        }

        return Reply(210, true, premium.With("status", "available"));
    }

    /// <summary>Answers a get command.</summary>
    /// <param name="name">The name.</param>
    /// <param name="type">The kind of data.</param>
    /// <returns>The answer.</returns>
    private string Get(string name, string? type)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return TakenElsewhere.Contains(name) && type == "all_info"
                ? Reply(200, true, OpenSrsAssoc.Empty.With("sponsoring_rsp", "0"))
                : Reply(480, false, null);
        }

        switch (type)
        {
            case "all_info":
                var servers = new OpenSrsList(
                    domain.Nameservers
                        .Select(
                            (server, index) => (OpenSrsValue)OpenSrsAssoc.Empty
                                .With("name", server)
                                .With("sort_order", (index + 1).ToString(CultureInfo.InvariantCulture)))
                        .ToList());
                return Reply(
                    200,
                    true,
                    OpenSrsAssoc.Empty
                        .With("sponsoring_rsp", "1")
                        .With("expiredate", Date(domain.Expires))
                        .With("auto_renew", Flag(domain.AutoRenew))
                        .With("let_expire", Flag(domain.LetExpire))
                        .With("nameserver_list", servers)
                        .With("contact_set", domain.ContactSet));
            case "domain_auth_info":
                return Reply(200, true, OpenSrsAssoc.Empty.With("domain_auth_info", domain.AuthCode));
            case "status":
                return Reply(
                    200,
                    true,
                    OpenSrsAssoc.Empty
                        .With("lock_state", Flag(domain.Locked))
                        .With("domain_supports", Flag(domain.LockSupported))
                        .With("can_modify", Flag(domain.CanModifyLock)));
            case "whois_privacy_state":
                return Reply(200, true, OpenSrsAssoc.Empty.With("state", domain.Privacy));
            default:
                return Reply(465, false, null);
        }
    }

    /// <summary>Answers a registration or a transfer order.</summary>
    /// <param name="name">The name.</param>
    /// <param name="attributes">The attributes of the order.</param>
    /// <returns>The answer.</returns>
    private string Register(string name, OpenSrsAssoc attributes)
    {
        if (attributes.Text("reg_type") == "transfer")
        {
            TransferStatus[name] = "pending_owner";
            Orders[name] = [new FakeOrder("transfer", "pending", true)];
            return Reply(200, true, OpenSrsAssoc.Empty.With("id", "1001").With("transfer_id", "2002"));
        }

        switch (RegisterMode)
        {
            case FakeRegisterMode.Asynchronous:
                Orders[name] = [new FakeOrder("new", "pending", true)];
                return Reply(250, true, OpenSrsAssoc.Empty.With("id", "1002").With("async_reason", "general"));
            case FakeRegisterMode.ForcedPending:
                Orders[name] = [new FakeOrder("new", "pending", false)];
                return Reply(200, true, OpenSrsAssoc.Empty.With("id", "1003").With("forced_pending", "1"));
            case FakeRegisterMode.Rejected:
                return Reply(RejectCode, false, null);
            default:
                var years = int.Parse(attributes.Text("period") ?? "1", CultureInfo.InvariantCulture);
                var domain = AddDomain(name);
                domain.Expires = domain.Expires.AddYears(years - 1);
                domain.AutoRenew = attributes.Text("auto_renew") == "1";
                domain.Privacy = attributes.Text("f_whois_privacy") == "1" ? "enabled" : "disabled";
                domain.ContactSet = attributes.Assoc("contact_set") ?? OpenSrsAssoc.Empty;
                if (attributes.List("nameserver_list") is { } servers)
                {
                    domain.Nameservers = servers.Items
                        .OfType<OpenSrsAssoc>()
                        .Select(server => server.Text("name") ?? string.Empty)
                        .ToList();
                }

                return Reply(200, true, OpenSrsAssoc.Empty.With("id", "1004").With("registration_code", "SYNTH"));
        }
    }

    /// <summary>Answers a transfer check.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private string CheckTransfer(string name)
    {
        var status = TransferStatus.GetValueOrDefault(name, "undef");
        var pending = status.StartsWith("pending", StringComparison.Ordinal);
        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty
                .With("noservice", "0")
                .With("status", status)
                .With("transferrable", Flag(!pending && !NotTransferable.Contains(name))));
    }

    /// <summary>Answers the cancel of a transfer.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private string CancelTransfer(string name)
    {
        if (TransferStatus.GetValueOrDefault(name) != "pending_owner")
        {
            return Reply(465, false, null);
        }

        TransferStatus[name] = "cancelled";
        Orders[name] = [new FakeOrder("transfer", "cancelled", false)];
        return Reply(200, true, null);
    }

    /// <summary>Answers a renewal, which needs the expiry year the registry holds.</summary>
    /// <param name="name">The name.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The answer.</returns>
    private string Renew(string name, OpenSrsAssoc attributes)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Reply(480, false, null);
        }

        if (attributes.Text("currentexpirationyear") != domain.Expires.Year.ToString(CultureInfo.InvariantCulture))
        {
            return Reply(555, false, null);
        }

        var years = int.Parse(attributes.Text("period") ?? "1", CultureInfo.InvariantCulture);
        domain.Expires = domain.Expires.AddYears(years);
        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty.With("registration expiration date", Date(domain.Expires)).With("order_id", "3001"));
    }

    /// <summary>Answers a modification.</summary>
    /// <param name="name">The name.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The answer.</returns>
    private string Modify(string name, OpenSrsAssoc attributes)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Reply(480, false, null);
        }

        switch (attributes.Text("data"))
        {
            case "status":
                domain.Locked = attributes.Text("lock_state") == "1";
                return Reply(200, true, null);
            case "expire_action":
                var autoRenew = attributes.Text("auto_renew") == "1";
                if (autoRenew == domain.AutoRenew)
                {
                    return Reply(220, true, null);
                }

                domain.AutoRenew = autoRenew;
                domain.LetExpire = attributes.Text("let_expire") == "1";
                return Reply(200, true, null);
            case "whois_privacy_state":
                domain.Privacy = attributes.Text("state") == "enable" ? "enabled" : "disabled";
                return Reply(200, true, null);
            case "contact_info":
                domain.ContactSet = attributes.Assoc("contact_set") ?? OpenSrsAssoc.Empty;
                var details = OpenSrsAssoc.Empty.With(name, OpenSrsAssoc.Empty.With("response_code", "200"));
                return Reply(200, true, OpenSrsAssoc.Empty.With("details", details));
            default:
                return Reply(465, false, null);
        }
    }

    /// <summary>Answers the replacement of the nameservers.</summary>
    /// <param name="name">The name.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The answer.</returns>
    private string AssignNameservers(string name, OpenSrsAssoc attributes)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Reply(480, false, null);
        }

        var assigned = attributes.List("assign_ns")?.Items
            .OfType<OpenSrsScalar>()
            .Select(scalar => scalar.Text)
            .ToList() ?? [];
        if (assigned.Any(server => !server.Contains('.')))
        {
            return Reply(465, false, null);
        }

        domain.Nameservers = assigned;
        return Reply(200, true, null);
    }

    /// <summary>Answers the read of a DNS zone.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private string GetDnsZone(string name)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Reply(480, false, null);
        }

        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty.With("nameservers_ok", Flag(domain.DnsServed)).With("records", domain.DnsRecords));
    }

    /// <summary>Answers the replacement of a DNS zone, which replaces every record.</summary>
    /// <param name="name">The name.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The answer.</returns>
    private string SetDnsZone(string name, OpenSrsAssoc attributes)
    {
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Reply(480, false, null);
        }

        if (attributes.Assoc("records") is not { } records)
        {
            return Reply(465, false, null);
        }

        domain.DnsRecords = records;
        return Reply(
            200,
            true,
            OpenSrsAssoc.Empty.With("nameservers_ok", Flag(domain.DnsServed)).With("records", records));
    }

    /// <summary>Answers the list of orders of a name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private string OrdersOf(string name)
    {
        var orders = Orders.GetValueOrDefault(name) ?? [];
        var list = new OpenSrsList(
            orders
                .Select(
                    (order, index) => (OpenSrsValue)OpenSrsAssoc.Empty
                        .With("id", (index + 1).ToString(CultureInfo.InvariantCulture))
                        .With("domain", name)
                        .With("status", order.Status)
                        .With("type", order.Type))
                .ToList());
        return Reply(200, true, OpenSrsAssoc.Empty.With("orders", list));
    }
}
