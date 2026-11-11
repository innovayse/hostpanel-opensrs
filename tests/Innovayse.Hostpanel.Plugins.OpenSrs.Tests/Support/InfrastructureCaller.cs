using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>A type whose only link to Infrastructure is a call inside a body, with no local and no signature.</summary>
internal static class InfrastructureCaller
{
    /// <summary>Signs a document; the call is the only mention of the signature class.</summary>
    /// <param name="body">The bytes.</param>
    /// <returns>The signature.</returns>
    public static string Run(byte[] body)
    {
        return OpenSrsSignature.Sign(body, "key");
    }
}
