using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Makes the credentials of the registrant profile an order creates. OpenSRS wants them on every registration and
/// transfer; the plugin never needs them again, because the reseller manages the domain with its own account, so they
/// are
/// random, are used once and are never stored, logged or returned.
/// </summary>
internal static class OpenSrsProfileCredentials
{
    /// <summary>The characters of a user name.</summary>
    private const string UsernameAlphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>The characters of a password: letters and digits, without the ones that look alike.</summary>
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    /// <summary>Makes a new user name.</summary>
    /// <returns>A random user name of the length OpenSRS takes.</returns>
    public static string NewUsername()
    {
        return RandomNumberGenerator.GetString(UsernameAlphabet, OpenSrsLimits.ProfileUsernameLength);
    }

    /// <summary>Makes a new password.</summary>
    /// <returns>A random password of the length OpenSRS takes. Secret.</returns>
    public static string NewPassword()
    {
        return RandomNumberGenerator.GetString(PasswordAlphabet, OpenSrsLimits.ProfilePasswordLength);
    }
}
