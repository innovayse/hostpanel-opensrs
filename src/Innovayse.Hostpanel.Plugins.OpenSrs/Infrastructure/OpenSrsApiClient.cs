using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure;

/// <summary>
/// Sends commands to OpenSRS on the client of the host's transport and reads the answers. It never repeats a request,
/// because the transport does not and the plugin decides about a retry through the idempotency of its operations. It
/// knows nothing of domains: it signs, sends, bounds the answer and parses it.
/// </summary>
internal sealed class OpenSrsApiClient : IOpenSrsApi
{
    /// <summary>The header that names the reseller.</summary>
    private const string UsernameHeader = "X-Username";

    /// <summary>The header that carries the signature of the document.</summary>
    private const string SignatureHeader = "X-Signature";

    /// <summary>The media type of a command.</summary>
    private const string XmlMediaType = "text/xml";

    /// <summary>The host's door to the network; every request is sent on a client it creates.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Sends the requests with a deadline, and reads and checks the answers within bounds.</summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where a failed exchange is recorded, by command and error type only. It is the plugin's logger, which the base
    /// class hands over as a non-generic <see cref="ILogger"/>, so the category stays the plugin's.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsApiClient"/> class.</summary>
    /// <param name="transport">The host's door to the network.</param>
    /// <param name="http">Sends the requests with a deadline, and reads and checks the answers within bounds.</param>
    /// <param name="logger">Where a failed exchange is recorded, by command and error type only.</param>
    public OpenSrsApiClient(IPanelTransport transport, PluginHttp http, ILogger logger)
    {
        _transport = transport;
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<OpenSrsReply> SendAsync(
        OpenSrsConnection connection,
        OpenSrsCommand command,
        CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(OpenSrsXmlWriter.Write(command));
        string text;
        try
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue(XmlMediaType);
            using var request = new HttpRequestMessage(HttpMethod.Post, connection.Endpoint)
            {
                Content = content,
            };
            request.Headers.Add(UsernameHeader, connection.Username);
            request.Headers.Add(SignatureHeader, OpenSrsSignature.Sign(body, connection.Key));

            // The host owns the connection pool behind the client, so it is used for this one command and not disposed.
            var client = _transport.CreateClient();
            using var response = await _http.SendAsync(client, request, OpenSrsLimits.RequestTimeout, ct);

            // A host older than SDK 3.7.0 may follow a redirect, which has posted the headers and the body to another
            // address already, so the answer is read only when it came from the address the command was built for.
            PluginHttp.EnsureFinalHost(response, connection.Endpoint);

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw OpenSrsApiException.HttpStatus((int)response.StatusCode);
            }

            var bytes = await _http.ReadBoundedAsync(
                response,
                OpenSrsLimits.MaxReplyBytes,
                OpenSrsLimits.RequestTimeout,
                ct);

            // UTF-8 whatever charset the response header names: the documents of the protocol are UTF-8, and a header
            // that disagrees would misread the bytes. A byte order mark still wins.
            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true);
            text = await reader.ReadToEndAsync(ct);
        }
        catch (PluginHttpException ex)
        {
            throw Failed(ex, command);
        }

        var reply = OpenSrsXmlReader.Read(text);
        if (reply.Is(OpenSrsResponseCode.ResellerAuthenticationFailed))
        {
            throw OpenSrsApiException.Authentication();
        }

        return reply;
    }

    /// <summary>
    /// Maps the failure of the HTTP helper to the plugin's own error. A failure of the transport or a deadline is
    /// recorded by command and error type only, because the text of an exchange could name the address.
    /// </summary>
    /// <param name="fault">The failure of the helper.</param>
    /// <param name="command">The command that was being sent.</param>
    /// <returns>The exception to throw.</returns>
    private OpenSrsApiException Failed(PluginHttpException fault, OpenSrsCommand command)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.UnexpectedHost:
                return OpenSrsApiException.Redirected();
            case PluginHttpFault.TooLarge:
                return OpenSrsApiException.Malformed();
            default:
                _logger.LogWarning(
                    "OpenSRS {Action} could not be exchanged ({ErrorType}).",
                    OpenSrsWireNames.For(command.Action),
                    fault.Fault);
                return OpenSrsApiException.Transport();
        }
    }
}
