namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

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
        return names.Select(name => Normalize(name)).ToList();
    }
}
