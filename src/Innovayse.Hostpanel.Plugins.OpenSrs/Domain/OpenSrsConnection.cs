using System.Text;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>
/// The account a command is sent as, with the address it is sent to. The key signs every command, so it is a secret,
/// and the user name can be an e-mail address: the generated <c>ToString</c> prints neither.
/// </summary>
/// <param name="Username">The reseller user name.</param>
/// <param name="Key">The reseller API key. Secret.</param>
/// <param name="Endpoint">The absolute address of the API, always <c>https</c>.</param>
/// <param name="TestMode">Whether the account is in test mode, so it may reach the test API only.</param>
internal sealed record OpenSrsConnection(string Username, string Key, Uri Endpoint, bool TestMode)
{
    /// <summary>The text printed in place of a secret.</summary>
    private const string Mask = "***";

    /// <summary>
    /// Prints the record without its secret members, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(Mask);
        builder.Append(", Key = ").Append(Mask);
        builder.Append(", Endpoint = ").Append(Endpoint);
        builder.Append(", TestMode = ").Append(TestMode);
        return true;
    }
}
