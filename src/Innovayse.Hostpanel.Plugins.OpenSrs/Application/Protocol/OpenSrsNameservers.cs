namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// The one form of a nameserver name the plugin compares and sends: trimmed and lower case. A name the host stores and
/// a name OpenSRS reports are the same server when they are the same in this form.
/// </summary>
internal static class OpenSrsNameservers
{
    /// <summary>Puts one nameserver name in the form the plugin compares and sends.</summary>
    /// <param name="name">The name as the host stored it or OpenSRS reported it.</param>
    /// <returns>The name without surrounding white space, in lower case.</returns>
    public static string Normalize(string name)
    {
        return name.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Puts a list of nameserver names in the form the plugin compares and sends, keeping their order.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <returns>The names in the form of <see cref="Normalize(string)"/>.</returns>
    public static IReadOnlyList<string> Normalize(IEnumerable<string> names)
    {
        return names.Select(Normalize).ToList();
    }

    /// <summary>
    /// Reads the nameservers an operation is asked to set: the names in the form of <see cref="Normalize(string)"/>,
    /// every one of which must be a name that can be sent. One validation serves the registration and the change of
    /// the nameservers, so neither lets an entry through that the other would refuse.
    /// </summary>
    /// <param name="names">The names the host handed over; an empty list asks for the defaults of OpenSRS.</param>
    /// <returns>
    /// The names in order, or <see langword="null"/> when one is blank or holds a character that cannot be sent.
    /// </returns>
    public static IReadOnlyList<string>? Wanted(IEnumerable<string> names)
    {
        var wanted = Normalize(names);
        return wanted.All(name => name.Length > 0 && OpenSrsCharacters.IsCarriedByXml(name)) ? wanted : null;
    }
}
