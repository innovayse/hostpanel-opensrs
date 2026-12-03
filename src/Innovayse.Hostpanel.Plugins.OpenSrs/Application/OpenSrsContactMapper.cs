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
            .With(OpenSrsKeys.Phone, PhoneOf(contact))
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
            PhoneOf(contact),
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country,
        }.All(OpenSrsCharacters.IsCarriedByXml);
    }

    /// <summary>
    /// Converts the registrant and the role contacts to the contact set OpenSRS takes. A role without a contact of its own
    /// gets the registrant, except the technical role: without one the technical contact of the reseller stays.
    /// </summary>
    /// <param name="registrant">The registrant contact of the host.</param>
    /// <param name="roles">The contacts of the other roles.</param>
    /// <returns>The contact set in the form of OpenSRS.</returns>
    public static OpenSrsContactSet ToContactSet(RegistrarContact registrant, RegistrarRoleContacts roles)
    {
        return new OpenSrsContactSet(
            ToOpenSrs(registrant),
            ToOpenSrs(roles.AdminOr(registrant)),
            ToOpenSrs(roles.BillingOr(registrant)),
            roles.Technical is { } tech ? ToOpenSrs(tech) : null);
    }

    /// <summary>
    /// Tells whether every contact of a registrant and its role contacts can be sent, by the rule of
    /// <see cref="IsSendable(RegistrarContact)"/>.
    /// </summary>
    /// <param name="registrant">The registrant contact of the host.</param>
    /// <param name="roles">The contacts of the other roles.</param>
    /// <returns><see langword="true"/> when no contact holds a character that cannot be sent.</returns>
    public static bool IsSendable(RegistrarContact registrant, RegistrarRoleContacts roles)
    {
        return IsSendable(registrant)
            && (roles.Admin is null || IsSendable(roles.Admin))
            && (roles.Technical is null || IsSendable(roles.Technical))
            && (roles.Billing is null || IsSendable(roles.Billing));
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
            PhoneOf(contact).Trim(),
            contact.Address1.Trim(),
            NullIfBlank(contact.Address2),
            contact.City.Trim(),
            contact.State.Trim(),
            contact.PostalCode.Trim(),
            contact.Country.Trim());
    }

    /// <summary>Puts the role contacts in the form <see cref="Normalize(RegistrarContact)"/> gives a contact.</summary>
    /// <param name="roles">The contacts of the roles.</param>
    /// <returns>The normalized role contacts; a missing role stays missing.</returns>
    public static RegistrarRoleContacts Normalize(RegistrarRoleContacts roles)
    {
        return new RegistrarRoleContacts(
            roles.Admin is null ? null : Normalize(roles.Admin),
            roles.Technical is null ? null : Normalize(roles.Technical),
            roles.Billing is null ? null : Normalize(roles.Billing));
    }

    /// <summary>Tells whether the contact OpenSRS holds for a role is the one wanted.</summary>
    /// <param name="wanted">The contact wanted, or <see langword="null"/> when the role is left as it is.</param>
    /// <param name="held">The contact OpenSRS holds for the role in its form, or <see langword="null"/> when it holds none.</param>
    /// <returns><see langword="true"/> when nothing is wanted or the held contact equals the wanted one.</returns>
    public static bool IsHeld(RegistrarContact? wanted, OpenSrsAssoc? held)
    {
        if (wanted is null)
        {
            return true;
        }

        return held is not null && ToContact(held) is { } current && Normalize(current) == Normalize(wanted);
    }

    /// <summary>
    /// Gives the phone number of a contact in the form OpenSRS takes (<c>+CC.NNNN</c>): the number the host parsed when it
    /// did, otherwise the free text the host stores.
    /// </summary>
    /// <param name="contact">The contact of the host.</param>
    /// <returns>The phone number.</returns>
    private static string PhoneOf(RegistrarContact contact)
    {
        return contact.PhoneNumber?.ToEpp() ?? contact.Phone;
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
