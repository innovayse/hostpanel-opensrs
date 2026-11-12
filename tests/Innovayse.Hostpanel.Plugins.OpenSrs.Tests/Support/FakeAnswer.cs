using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>Builds the HTTP answers the tests put in place of the fake OpenSRS' own.</summary>
internal static class FakeAnswer
{
    /// <summary>Builds an answer with HTTP status 200 and a document.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Ok(string document)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(document, Encoding.UTF8, "text/xml"),
        };
    }

    /// <summary>Builds an answer with an HTTP status and no document.</summary>
    /// <param name="status">The status.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Status(HttpStatusCode status)
    {
        return new HttpResponseMessage(status);
    }
}
