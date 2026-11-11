using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

/// <summary>Signs a command the way the OpenSRS XML API requires.</summary>
internal static class OpenSrsSignature
{
    /// <summary>
    /// Signs the exact bytes of a command. The signature is the MD5 digest, in lower case hexadecimal, of the digest of
    /// the
    /// document followed by the key, followed by the key again. MD5 is what the protocol prescribes; the plugin gains
    /// no
    /// security from it and relies on HTTPS for the secrecy of the exchange.
    /// </summary>
    /// <param name="body">The bytes of the document, exactly as they are sent.</param>
    /// <param name="key">The reseller API key. Secret.</param>
    /// <returns>The value of the <c>X-Signature</c> header.</returns>
    public static string Sign(byte[] body, string key)
    {
        var inner = Hex(MD5.HashData(body.Concat(Encoding.UTF8.GetBytes(key)).ToArray()));
        return Hex(MD5.HashData(Encoding.UTF8.GetBytes(inner + key)));
    }

    /// <summary>Writes a digest in lower case hexadecimal.</summary>
    /// <param name="digest">The digest.</param>
    /// <returns>The hexadecimal text.</returns>
    private static string Hex(byte[] digest)
    {
        return Convert.ToHexString(digest).ToLowerInvariant();
    }
}
