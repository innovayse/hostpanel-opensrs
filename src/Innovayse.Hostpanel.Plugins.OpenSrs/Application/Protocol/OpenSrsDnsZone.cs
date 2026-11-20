using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// The DNS zone OpenSRS hosts for a domain, and the one place that converts a record between the form of the host and
/// the form of OpenSRS. OpenSRS keeps no TTL per record and replaces the whole zone on every write, so the zone is read
/// completely, changed in memory and written back as a whole. A zone with anything the plugin cannot represent is never
/// read as a zone, so a write can never drop what it did not understand.
/// </summary>
internal sealed class OpenSrsDnsZone
{
    /// <summary>The host the panel uses for the zone itself; OpenSRS names it with an empty string.</summary>
    public const string ApexHost = "@";

    /// <summary>The TTL the plugin reports for every record, because OpenSRS keeps none per record.</summary>
    public const int UnknownTtl = 0;

    /// <summary>The highest priority, weight or port a record can carry.</summary>
    private const int MaxNumber = 65535;

    /// <summary>The number of parts of the value of a service locator record: weight, port and target.</summary>
    private const int ServiceValueParts = 3;

    /// <summary>The record types the plugin can read and write, in the order the zone is written.</summary>
    private static readonly RegistrarDnsRecordType[] SupportedTypes =
    [
        RegistrarDnsRecordType.A,
        RegistrarDnsRecordType.Aaaa,
        RegistrarDnsRecordType.Cname,
        RegistrarDnsRecordType.Mx,
        RegistrarDnsRecordType.Srv,
        RegistrarDnsRecordType.Txt,
    ];

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDnsZone"/> class.</summary>
    /// <param name="records">The records of the zone.</param>
    /// <param name="servedByOpenSrs">Whether the domain uses the nameservers of the OpenSRS DNS service.</param>
    private OpenSrsDnsZone(IReadOnlyList<RegistrarDnsRecord> records, bool servedByOpenSrs)
    {
        Records = records;
        ServedByOpenSrs = servedByOpenSrs;
    }

    /// <summary>Gets the records of the zone, in the order OpenSRS lists them by type.</summary>
    public IReadOnlyList<RegistrarDnsRecord> Records { get; }

    /// <summary>
    /// Gets a value that says the domain uses the nameservers of the OpenSRS DNS service, so a change of the zone is
    /// what the world sees.
    /// </summary>
    public bool ServedByOpenSrs { get; }

    /// <summary>Reads the answer to a read of a zone.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>
    /// The zone, or <see langword="null"/> when the answer is not a plain success, lacks the records or the flag that
    /// says who serves the zone, holds a record type the plugin does not represent, or holds a record that lacks a
    /// field of its type.
    /// </returns>
    public static OpenSrsDnsZone? From(OpenSrsReply reply)
    {
        if (!reply.IsOk
            || OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.NameserversOk)) is not { } served
            || ReadRecords(reply.Attributes.Get(OpenSrsKeys.Records)) is not { } records)
        {
            return null;
        }

        return new OpenSrsDnsZone(records, served);
    }

    /// <summary>Tells whether the plugin represents a record type.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> for the types OpenSRS keeps in a zone.</returns>
    public static bool IsSupported(RegistrarDnsRecordType type)
    {
        return SupportedTypes.Contains(type);
    }

    /// <summary>
    /// Tells whether a record can be written: its type is represented, its value fits the type, and nothing in it is a
    /// character XML cannot carry.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <returns><see langword="true"/> when the record becomes an item of a zone.</returns>
    public static bool IsWritable(RegistrarDnsRecord record)
    {
        return ToItem(record) is not null;
    }

    /// <summary>Tells whether two records are the same record, which is how the host names a record to OpenSRS.</summary>
    /// <param name="left">One record.</param>
    /// <param name="right">The other record.</param>
    /// <returns>
    /// <see langword="true"/> when type, host, value and, for a record that has one, priority agree. The TTL and the id
    /// are never compared, because OpenSRS keeps neither.
    /// </returns>
    public static bool Matches(RegistrarDnsRecord left, RegistrarDnsRecord right)
    {
        return left.Type == right.Type
            && string.Equals(NormalizeHost(left.Host), NormalizeHost(right.Host), StringComparison.Ordinal)
            && string.Equals(NormalizeValue(left), NormalizeValue(right), StringComparison.Ordinal)
            && (!HasPriority(left.Type) || left.Priority == right.Priority);
    }

    /// <summary>Writes records as the <c>records</c> attribute of a zone write, grouped by type.</summary>
    /// <param name="records">The records of the whole zone.</param>
    /// <returns>The attribute, or <see langword="null"/> when a record cannot be written.</returns>
    public static OpenSrsAssoc? ToAttribute(IReadOnlyList<RegistrarDnsRecord> records)
    {
        var items = new List<(string Type, OpenSrsAssoc Item)>();
        foreach (var record in records)
        {
            if (ToItem(record) is not { } item)
            {
                return null;
            }

            items.Add(item);
        }

        var attribute = OpenSrsAssoc.Empty;
        foreach (var type in SupportedTypes.Select(TypeName).Distinct())
        {
            var ofType = items.Where(item => item.Type == type).Select(item => (OpenSrsValue)item.Item).ToList();
            if (ofType.Count > 0)
            {
                attribute = attribute.With(type, new OpenSrsList(ofType));
            }
        }

        return attribute;
    }

    /// <summary>Prints the type only, because a zone can name hosts of a client.</summary>
    /// <returns>The type name.</returns>
    public override string ToString()
    {
        return nameof(OpenSrsDnsZone);
    }

    /// <summary>Names the key of the list that holds the records of a type.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The type name as OpenSRS writes it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The type is not one the plugin represents.</exception>
    private static string TypeName(RegistrarDnsRecordType type)
    {
        return type switch
        {
            RegistrarDnsRecordType.A => OpenSrsKeys.RecordA,
            RegistrarDnsRecordType.Aaaa => OpenSrsKeys.RecordAaaa,
            RegistrarDnsRecordType.Cname => OpenSrsKeys.RecordCname,
            RegistrarDnsRecordType.Mx => OpenSrsKeys.RecordMx,
            RegistrarDnsRecordType.Srv => OpenSrsKeys.RecordSrv,
            RegistrarDnsRecordType.Txt => OpenSrsKeys.RecordTxt,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a record type of the plugin."),
        };
    }

    /// <summary>Tells whether a record type carries a priority.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> for a mail exchanger and a service locator.</returns>
    private static bool HasPriority(RegistrarDnsRecordType type)
    {
        return type is RegistrarDnsRecordType.Mx or RegistrarDnsRecordType.Srv;
    }

    /// <summary>Puts the host of a record in the one form two hosts are compared in.</summary>
    /// <param name="host">The host, where empty and <c>@</c> both mean the zone itself.</param>
    /// <returns>The host, lower case, with <c>@</c> for the zone itself.</returns>
    private static string NormalizeHost(string host)
    {
        var trimmed = host.Trim().ToLowerInvariant();
        return trimmed.Length == 0 ? ApexHost : trimmed;
    }

    /// <summary>Puts the value of a record in the one form two values are compared in.</summary>
    /// <param name="record">The record.</param>
    /// <returns>
    /// The value trimmed; for a record whose value is a name or an address, lower case and without the final dot.
    /// </returns>
    private static string NormalizeValue(RegistrarDnsRecord record)
    {
        var value = record.Value.Trim();
        return record.Type == RegistrarDnsRecordType.Txt ? value : value.TrimEnd('.').ToLowerInvariant();
    }

    /// <summary>Reads the <c>records</c> item of an answer.</summary>
    /// <param name="value">The item, or <see langword="null"/> when the answer has none.</param>
    /// <returns>
    /// The records, empty for an empty zone; <see langword="null"/> when the item is missing or is not a zone the
    /// plugin represents completely.
    /// </returns>
    private static List<RegistrarDnsRecord>? ReadRecords(OpenSrsValue? value)
    {
        switch (value)
        {
            case OpenSrsList { Items.Count: 0 }:
                return [];
            case OpenSrsAssoc byType:
                var records = new List<RegistrarDnsRecord>();
                foreach (var type in SupportedTypes)
                {
                    if (byType.Get(TypeName(type)) is { } ofType && !ReadOfType(type, ofType, records))
                    {
                        return null;
                    }
                }

                var known = SupportedTypes.Select(TypeName).ToHashSet(StringComparer.Ordinal);
                return byType.Items.All(pair => known.Contains(pair.Key)) ? records : null;
            default:
                return null;
        }
    }

    /// <summary>Reads the list of records of one type.</summary>
    /// <param name="type">The type.</param>
    /// <param name="value">The list.</param>
    /// <param name="into">Receives the records read.</param>
    /// <returns><see langword="true"/> when every item is a record of the type with the fields the type needs.</returns>
    private static bool ReadOfType(RegistrarDnsRecordType type, OpenSrsValue value, List<RegistrarDnsRecord> into)
    {
        if (value is not OpenSrsList list)
        {
            return false;
        }

        foreach (var item in list.Items)
        {
            if (item is not OpenSrsAssoc entry || ReadRecord(type, entry) is not { } record)
            {
                return false;
            }

            into.Add(record);
        }

        return true;
    }

    /// <summary>Reads one record.</summary>
    /// <param name="type">The type.</param>
    /// <param name="entry">The record as OpenSRS lists it.</param>
    /// <returns>The record, or <see langword="null"/> when a field the type needs is missing or unreadable.</returns>
    private static RegistrarDnsRecord? ReadRecord(RegistrarDnsRecordType type, OpenSrsAssoc entry)
    {
        var host = entry.Text(OpenSrsKeys.Subdomain) ?? string.Empty;
        return type switch
        {
            RegistrarDnsRecordType.A => Record(type, host, entry.Text(OpenSrsKeys.IpAddress), null),
            RegistrarDnsRecordType.Aaaa => Record(type, host, entry.Text(OpenSrsKeys.Ipv6Address), null),
            RegistrarDnsRecordType.Cname => Record(type, host, entry.Text(OpenSrsKeys.Hostname), null),
            RegistrarDnsRecordType.Txt => Record(type, host, entry.Text(OpenSrsKeys.Text), null),
            RegistrarDnsRecordType.Mx => ReadPriority(entry) is { } priority
                ? Record(type, host, entry.Text(OpenSrsKeys.Hostname), priority)
                : null,
            RegistrarDnsRecordType.Srv => ReadService(host, entry),
            _ => null,
        };
    }

    /// <summary>Reads a service locator record, whose weight and port the host keeps in the value.</summary>
    /// <param name="host">The host of the record.</param>
    /// <param name="entry">The record as OpenSRS lists it.</param>
    /// <returns>The record, or <see langword="null"/> when a field is missing or unreadable.</returns>
    private static RegistrarDnsRecord? ReadService(string host, OpenSrsAssoc entry)
    {
        if (ReadPriority(entry) is not { } priority
            || ReadNumber(entry.Text(OpenSrsKeys.Weight)) is not { } weight
            || ReadNumber(entry.Text(OpenSrsKeys.Port)) is not { } port
            || entry.Text(OpenSrsKeys.Hostname) is not { Length: > 0 } target)
        {
            return null;
        }

        var value = string.Join(
            ' ',
            weight.ToString(CultureInfo.InvariantCulture),
            port.ToString(CultureInfo.InvariantCulture),
            target);
        return Record(RegistrarDnsRecordType.Srv, host, value, priority);
    }

    /// <summary>Builds a record of the host's form from what OpenSRS listed.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The name inside the zone, empty for the zone itself.</param>
    /// <param name="value">The value, or <see langword="null"/> when the item was missing.</param>
    /// <param name="priority">The priority, or <see langword="null"/> for a type without one.</param>
    /// <returns>The record, or <see langword="null"/> when the value was missing.</returns>
    private static RegistrarDnsRecord? Record(RegistrarDnsRecordType type, string host, string? value, int? priority)
    {
        return value is null
            ? null
            : new RegistrarDnsRecord(
                null,
                type,
                host.Length == 0 ? ApexHost : host,
                value,
                UnknownTtl,
                priority);
    }

    /// <summary>Reads the priority of a record.</summary>
    /// <param name="entry">The record as OpenSRS lists it.</param>
    /// <returns>The priority, or <see langword="null"/> when it is missing or not a number.</returns>
    private static int? ReadPriority(OpenSrsAssoc entry)
    {
        return ReadNumber(entry.Text(OpenSrsKeys.Priority));
    }

    /// <summary>Reads a whole number from 0 to 65535.</summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <returns>The number, or <see langword="null"/> when the text is not one.</returns>
    private static int? ReadNumber(string? text)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number <= MaxNumber
                ? number
                : null;
    }

    /// <summary>
    /// Tells whether the priority of a record fits its type: a mail exchanger and a service locator need one, and any other
    /// type has none, where the host's zero means "no priority" as well as a missing value.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <returns><see langword="true"/> when the priority is present exactly where the type takes one.</returns>
    private static bool HasValidPriorityPresence(RegistrarDnsRecord record)
    {
        return HasPriority(record.Type) ? record.Priority.HasValue : record.Priority is null or 0;
    }

    /// <summary>Converts a record to the item OpenSRS takes for its type.</summary>
    /// <param name="record">The record.</param>
    /// <returns>
    /// The type name and the item, or <see langword="null"/> when the type is not represented, the value is blank or does
    /// not fit the type, or a text holds a character XML cannot carry.
    /// </returns>
    private static (string Type, OpenSrsAssoc Item)? ToItem(RegistrarDnsRecord record)
    {
        var value = record.Value.Trim();
        var host = NormalizeHost(record.Host);
        var name = host == ApexHost ? string.Empty : host;
        if (!IsSupported(record.Type)
            || value.Length == 0
            || !OpenSrsCharacters.IsCarriedByXml(record.Host)
            || !OpenSrsCharacters.IsCarriedByXml(record.Value)
            || !HasValidPriorityPresence(record)
            || record.Priority > MaxNumber
            || record.Priority < 0)
        {
            return null;
        }

        var start = OpenSrsAssoc.Empty.With(OpenSrsKeys.Subdomain, name);
        OpenSrsAssoc? item = record.Type switch
        {
            RegistrarDnsRecordType.A => start.With(OpenSrsKeys.IpAddress, value),
            RegistrarDnsRecordType.Aaaa => start.With(OpenSrsKeys.Ipv6Address, value),
            RegistrarDnsRecordType.Cname => start.With(OpenSrsKeys.Hostname, value),
            RegistrarDnsRecordType.Txt => start.With(OpenSrsKeys.Text, value),
            RegistrarDnsRecordType.Mx => start
                .With(OpenSrsKeys.Hostname, value)
                .With(OpenSrsKeys.Priority, Number(record.Priority.GetValueOrDefault())),
            _ => ServiceItem(start, value, record.Priority.GetValueOrDefault()),
        };
        return item is null ? null : (TypeName(record.Type), item);
    }

    /// <summary>Adds the fields of a service locator record, which the host keeps as <c>weight port target</c>.</summary>
    /// <param name="item">The item with the name so far.</param>
    /// <param name="value">The value of the host: weight, port and target, separated by blanks.</param>
    /// <param name="priority">The priority.</param>
    /// <returns>The item, or <see langword="null"/> when the value is not of that form.</returns>
    private static OpenSrsAssoc? ServiceItem(OpenSrsAssoc item, string value, int priority)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != ServiceValueParts || ReadNumber(parts[0]) is not { } weight
            || ReadNumber(parts[1]) is not { } port)
        {
            return null;
        }

        return item
            .With(OpenSrsKeys.Priority, Number(priority))
            .With(OpenSrsKeys.Weight, Number(weight))
            .With(OpenSrsKeys.Port, Number(port))
            .With(OpenSrsKeys.Hostname, parts[2]);
    }

    /// <summary>Writes a number the way OpenSRS reads it.</summary>
    /// <param name="number">The number.</param>
    /// <returns>The scalar holding the number in invariant form.</returns>
    private static OpenSrsScalar Number(int number)
    {
        return new OpenSrsScalar(number.ToString(CultureInfo.InvariantCulture));
    }
}
