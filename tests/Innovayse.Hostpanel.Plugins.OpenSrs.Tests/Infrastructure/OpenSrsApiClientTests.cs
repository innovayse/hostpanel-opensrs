using System.Globalization;
using System.Net;
using System.Text;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Infrastructure;

/// <summary>The API client: what it sends, and what it does with an answer that is not a plain success.</summary>
public sealed class OpenSrsApiClientTests
{
    /// <summary>A key that must never leave the plugin except as a signature.</summary>
    private const string SecretKey = "SYNTHETIC-KEY-9f3a";

    /// <summary>The connection every test sends on.</summary>
    private static readonly OpenSrsConnection Connection = new(
        "example-reseller",
        SecretKey,
        new Uri("https://api.example.test:55443/"));

    /// <summary>The command every test sends.</summary>
    private static readonly OpenSrsCommand Command = new(OpenSrsAction.GetBalance, OpenSrsObject.Domain, null);

    /// <summary>Builds a client over a handler.</summary>
    /// <param name="handler">The stand-in server.</param>
    /// <returns>The client.</returns>
    private static OpenSrsApiClient ClientOver(HttpMessageHandler handler)
    {
        return new OpenSrsApiClient(new StubPanelTransport(handler), NullLogger.Instance);
    }

    /// <summary>Builds an answer with a body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static Task<HttpResponseMessage> Answer(HttpStatusCode status, string body)
    {
        return Task.FromResult(
            new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "text/xml") });
    }

    /// <summary>
    /// The request is a post of text/xml to the address, with the user name and a signature that matches the body, and
    /// the key is nowhere in it.
    /// </summary>
    [Fact]
    public async Task SendAsync_Command_SendsTheSignedDocument()
    {
        var handler = new DelegateHandler(_ => Answer(HttpStatusCode.OK, FakeOpenSrsServer.Reply(200, true, null)));

        var reply = await ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None);

        Assert.True(reply.IsOk);
        var request = handler.Last!;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://api.example.test:55443/"), request.RequestUri);
        Assert.Equal("text/xml", request.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("example-reseller", request.Headers.GetValues("X-Username").Single());
        Assert.Equal(
            OpenSrsSignature.Sign(Encoding.UTF8.GetBytes(handler.LastBody), SecretKey),
            request.Headers.GetValues("X-Signature").Single());
        Assert.DoesNotContain(SecretKey, handler.LastBody, StringComparison.Ordinal);
        Assert.DoesNotContain(SecretKey, request.RequestUri?.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An HTTP status other than 200 is a failure, whatever the body says.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task SendAsync_NotOk_ThrowsHttpStatus(HttpStatusCode status)
    {
        var handler = new DelegateHandler(_ => Answer(status, FakeOpenSrsServer.Reply(200, true, null)));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.HttpStatus, failure.Failure);
        var code = ((int)status).ToString(CultureInfo.InvariantCulture);
        Assert.Contains(code, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer that the reseller was not authenticated throws, so no operation can mistake it for a refusal.
    /// </summary>
    [Fact]
    public async Task SendAsync_AuthenticationError_ThrowsAuthentication()
    {
        var handler = new DelegateHandler(_ => Answer(HttpStatusCode.OK, FakeOpenSrsServer.Reply(410, false, null)));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Authentication, failure.Failure);
    }

    /// <summary>An answer that is not a document of the protocol is malformed.</summary>
    [Fact]
    public async Task SendAsync_NotXml_ThrowsMalformed()
    {
        var handler = new DelegateHandler(_ => Answer(HttpStatusCode.OK, "<html>maintenance</html>"));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }

    /// <summary>An answer larger than the limit is refused.</summary>
    [Fact]
    public async Task SendAsync_TooLarge_ThrowsMalformed()
    {
        var declared = new DelegateHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new string('a', OpenSrsLimits.MaxReplyBytes + 1)),
            };
            return Task.FromResult(response);
        });

        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            (await Assert.ThrowsAsync<OpenSrsApiException>(
                () => ClientOver(declared).SendAsync(Connection, Command, CancellationToken.None))).Failure);
    }

    /// <summary>
    /// A connection that fails is a transport failure whose message and log line name neither the key nor the address.
    /// </summary>
    [Fact]
    public async Task SendAsync_ConnectionFails_ThrowsTransportWithoutSecrets()
    {
        var handler = new DelegateHandler(_ => throw new HttpRequestException("failed with " + SecretKey));
        var logger = new RecordingLogger();
        var client = new OpenSrsApiClient(new StubPanelTransport(handler), logger);

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => client.SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Transport, failure.Failure);
        Assert.DoesNotContain(SecretKey, failure.ToString(), StringComparison.Ordinal);
        Assert.All(logger.Messages, line => Assert.DoesNotContain(SecretKey, line, StringComparison.Ordinal));
        Assert.Single(logger.Messages);
    }

    /// <summary>A cancelled call is cancelled, not a transport failure.</summary>
    [Fact]
    public async Task SendAsync_Cancelled_ThrowsOperationCanceled()
    {
        using var source = new CancellationTokenSource();
        var handler = new DelegateHandler(_ =>
        {
            source.Cancel();
            throw new OperationCanceledException(source.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientOver(handler).SendAsync(Connection, Command, source.Token));
    }
}
