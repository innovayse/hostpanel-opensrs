namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// A value of the data structure OpenSRS sends and receives: a scalar, a list or an associative array. The structure
/// can carry a password, an authorization code or a contact, so no value prints its content.
/// </summary>
internal abstract class OpenSrsValue
{
    /// <summary>Makes a scalar of a text, so a command can be written without wrapping every text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The scalar holding the text.</returns>
    public static implicit operator OpenSrsValue(string text)
    {
        return new OpenSrsScalar(text);
    }
}
