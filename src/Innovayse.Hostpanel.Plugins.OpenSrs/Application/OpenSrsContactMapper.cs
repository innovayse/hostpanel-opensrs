using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Converts a contact between the form of the host and the form of OpenSRS. It is the one place that knows both.
/// </summary>
internal static class OpenSrsContactMapper
{
    /// <summary>
    /// Converts a contact to the form OpenSRS takes. The values are passed on as they are: OpenSRS judges the formats.
    /// </summary>
    /// <param name="contact">The contact of the host.</param>
    /// <returns>The contact in the form of OpenSRS.</returns>
    public static OpenSrsAssoc ToOpenSrs(RegistrarContact contact)
    {
        return OpenSrsAssoc.Empty
            .With(OpenSrsKeys.FirstName, contact.FirstName)
            .With(OpenSrsKeys.LastName, contact.LastName)
            .With(OpenSrsKeys.OrganizationName, contact.Organization ?? string.Empty)
            .With(OpenSrsKeys.Email, contact.Email)
            .With(OpenSrsKeys.Phone, contact.Phone)
            .With(OpenSrsKeys.Address1, contact.Address1)
            .With(OpenSrsKeys.Address2, contact.Address2 ?? string.Empty)
            .With(OpenSrsKeys.Address3, string.Empty)
            .With(OpenSrsKeys.City, contact.City)
            .With(OpenSrsKeys.State, contact.State)
            .With(OpenSrsKeys.PostalCode, contact.PostalCode)
            .With(OpenSrsKeys.Country, contact.Country);
    }

    /// <summary>
    /// Tells whether every field of a contact can be sent. A field with a character XML cannot carry will never become
    /// sendable, so the caller refuses it before it sends anything.
    /// </summary>
    /// <param name="contact">The contact of the host.</param>
    /// <returns><see langword="true"/> when no field holds a character that cannot be sent.</returns>
    public static bool IsSendable(RegistrarContact contact)
    {
        return new[]
        {
            contact.FirstName,
            contact.LastName,
            contact.Organization,
            contact.Email,
            contact.Phone,
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country,
        }.All(OpenSrsCharacters.IsCarriedByXml);
    }

    /// <summary>Converts a contact of OpenSRS to the form of the host.</summary>
    /// <param name="owner">The contact in the form of OpenSRS.</param>
    /// <returns>The contact, or <see langword="null"/> when a field every contact has is missing.</returns>
    public static RegistrarContact? ToContact(OpenSrsAssoc owner)
    {
        var firstName = owner.Text(OpenSrsKeys.FirstName);
        var lastName = owner.Text(OpenSrsKeys.LastName);
        var email = owner.Text(OpenSrsKeys.Email);
        var phone = owner.Text(OpenSrsKeys.Phone);
        var address1 = owner.Text(OpenSrsKeys.Address1);
        var city = owner.Text(OpenSrsKeys.City);
        var state = owner.Text(OpenSrsKeys.State);
        var postalCode = owner.Text(OpenSrsKeys.PostalCode);
        var country = owner.Text(OpenSrsKeys.Country);
        if (firstName is null || lastName is null || email is null || phone is null || address1 is null
            || city is null || state is null || postalCode is null || country is null)
        {
            return null;
        }

        return new RegistrarContact(
            firstName,
            lastName,
            Optional(owner, OpenSrsKeys.OrganizationName),
            email,
            phone,
            address1,
            Optional(owner, OpenSrsKeys.Address2),
            city,
            state,
            postalCode,
            country);
    }

    /// <summary>
    /// Puts a contact in a form two contacts can be compared in: no surrounding blanks, no empty optional field.
    /// </summary>
    /// <param name="contact">The contact.</param>
    /// <returns>The normalized contact.</returns>
    public static RegistrarContact Normalize(RegistrarContact contact)
    {
        return new RegistrarContact(
            contact.FirstName.Trim(),
            contact.LastName.Trim(),
            NullIfBlank(contact.Organization),
            contact.Email.Trim(),
            contact.Phone.Trim(),
            contact.Address1.Trim(),
            NullIfBlank(contact.Address2),
            contact.City.Trim(),
            contact.State.Trim(),
            contact.PostalCode.Trim(),
            contact.Country.Trim());
    }

    /// <summary>Reads an optional text of a contact.</summary>
    /// <param name="owner">The contact in the form of OpenSRS.</param>
    /// <param name="key">The name of the item.</param>
    /// <returns>The text, or <see langword="null"/> when it is missing or blank.</returns>
    private static string? Optional(OpenSrsAssoc owner, string key)
    {
        return NullIfBlank(owner.Text(key));
    }

    /// <summary>Turns a blank text into <see langword="null"/>.</summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when it is blank.</returns>
    private static string? NullIfBlank(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
