namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// The contacts of a domain by role, in the form of OpenSRS. They are personal data, so the record prints the type only.
/// </summary>
/// <param name="Owner">The registrant.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Billing">The billing contact.</param>
/// <param name="Tech">
/// The technical contact, or <see langword="null"/> when the host sent none and the technical contact of the reseller
/// stays.
/// </param>
internal sealed record OpenSrsContactSet(
    OpenSrsAssoc Owner,
    OpenSrsAssoc Admin,
    OpenSrsAssoc Billing,
    OpenSrsAssoc? Tech)
{
    /// <summary>Prints the type only, because the contacts are personal data.</summary>
    /// <returns>The type name.</returns>
    public override string ToString()
    {
        return nameof(OpenSrsContactSet);
    }
}
