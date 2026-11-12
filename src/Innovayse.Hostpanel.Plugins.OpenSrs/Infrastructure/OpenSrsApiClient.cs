using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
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

    /// <summary>The size of the pieces an answer is read in, in bytes.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>The host's door to the network; every request is sent on a client it creates.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// Where a failed exchange is recorded, by command and error type only. It is the plugin's logger, which the base
    /// class hands over as a non-generic <see cref="ILogger"/>, so the category stays the plugin's.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsApiClient"/> class.</summary>
    /// <param name="transport">The host's door to the network.</param>
    /// <param name="logger">Where a failed exchange is recorded, by command and error type only.</param>
    public OpenSrsApiClient(IPanelTransport transport, ILogger logger)
    {
        _transport = transport;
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
            var http = _transport.CreateClient();
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

            // A redirect the client followed has posted the headers and the body to another address already, so the
            // answer is read only when it came from a host of OpenSRS, and the call fails otherwise.
            if (response.RequestMessage?.RequestUri is not { } answeredFrom
                || !OpenSrsHosts.Serves(answeredFrom, connection.TestMode))
            {
                throw OpenSrsApiException.Redirected();
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw OpenSrsApiException.HttpStatus((int)response.StatusCode);
            }

            text = await ReadBoundedAsync(response.Content, ct);
        }
        catch (Exception ex) when (ex is not OpenSrsApiException && !ct.IsCancellationRequested)
        {
            // The exception type only: its text could name the address or echo a header.
            _logger.LogWarning(
                "OpenSRS {Action} could not be exchanged ({ErrorType}).",
                OpenSrsWireNames.For(command.Action),
                ex.GetType().Name);
            throw OpenSrsApiException.Transport();
        }

        var reply = OpenSrsXmlReader.Read(text);
        if (reply.Is(OpenSrsResponseCode.ResellerAuthenticationFailed))
        {
            throw OpenSrsApiException.Authentication();
        }

        return reply;
    }

    /// <summary>Reads the body of an answer, and refuses to read more than the plugin allows.</summary>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body, decoded as UTF-8 unless a byte order mark says otherwise.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The body is longer than the limit, by its declared length or while it is read.
    /// </exception>
    private static async Task<string> ReadBoundedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > OpenSrsLimits.MaxReplyBytes)
        {
            throw OpenSrsApiException.Malformed();
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > OpenSrsLimits.MaxReplyBytes)
            {
                throw OpenSrsApiException.Malformed();
            }

            buffer.Write(chunk, 0, read);
        }

        // UTF-8 whatever charset the response header names: the documents of the protocol are UTF-8, and a header that
        // disagrees would misread the bytes. A byte order mark still wins.
        buffer.Position = 0;
        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }
}
