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

    /// <summary>The size of the pieces the client reads an answer in; the endless stream allows one more.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>The connection every test sends on: a sandbox account at the test API.</summary>
    private static readonly OpenSrsConnection Connection = new(
        "example-reseller",
        SecretKey,
        OpenSrsHosts.Test,
        true);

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
        Assert.Equal(OpenSrsHosts.Test, request.RequestUri);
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
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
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

    /// <summary>
    /// An answer that declares more than the limit is refused before a byte of it is read: the stream fails at its
    /// first read, so only the check of the declared length can end the call as malformed.
    /// </summary>
    [Fact]
    public async Task SendAsync_DeclaredLengthOverTheLimit_ThrowsMalformedWithoutReading()
    {
        var handler = new DelegateHandler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new EndlessContent(OpenSrsLimits.MaxReplyBytes + 1L, 0),
            }));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }

    /// <summary>
    /// An answer with no declared length that never ends is cut at the limit: the stream fails if the client takes
    /// more than one piece past the limit, so only the count of the bytes read can end the call as malformed.
    /// </summary>
    [Fact]
    public async Task SendAsync_NoDeclaredLengthPastTheLimit_ThrowsMalformedAtTheLimit()
    {
        var handler = new DelegateHandler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new EndlessContent(null, OpenSrsLimits.MaxReplyBytes + (long)ChunkBytes),
            }));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }

    /// <summary>
    /// An exchange that ended at a host that is not OpenSRS, because a redirect was followed, or in the clear, is a
    /// failure whatever it answered: the headers and the body have been posted there already.
    /// </summary>
    /// <param name="address">The address the answer came from.</param>
    [Theory]
    [InlineData("https://elsewhere.example.test/")]
    [InlineData("http://horizon.opensrs.net:55443/")]
    [InlineData("https://horizon.opensrs.net@elsewhere.example.test/")]
    [InlineData("https://horizon.opensrs.net:8443/")]
    public async Task SendAsync_AnsweredFromAnotherAddress_ThrowsRedirected(string address)
    {
        var handler = new DelegateHandler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(FakeOpenSrsServer.Reply(200, true, null), Encoding.UTF8, "text/xml"),
                RequestMessage = new HttpRequestMessage(HttpMethod.Post, address),
            }));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => ClientOver(handler).SendAsync(Connection, Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Redirected, failure.Failure);
        Assert.DoesNotContain("elsewhere", failure.Message, StringComparison.Ordinal);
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

    /// <summary>
    /// A read of the body that fails with an I/O error is a transport failure that keeps neither the error nor its
    /// text, and the log line holds no key.
    /// </summary>
    [Fact]
    public async Task SendAsync_BodyReadFailsWithIoError_ThrowsTransportWithoutInnerException()
    {
        var failure = await FailedBodyReadAsync(new IOException("connection reset with " + SecretKey));

        Assert.Equal(OpenSrsApiFailure.Transport, failure.Failure);
        Assert.Null(failure.InnerException);
        Assert.DoesNotContain(SecretKey, failure.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A read of the body that runs into a timeout of the host's client, which reports it as a cancelled task though
    /// the call was not cancelled, is a transport failure and not a cancellation, with no inner exception.
    /// </summary>
    [Fact]
    public async Task SendAsync_BodyReadTimesOut_ThrowsTransportWithoutInnerException()
    {
        var failure = await FailedBodyReadAsync(new TaskCanceledException("timed out", new TimeoutException()));

        Assert.Equal(OpenSrsApiFailure.Transport, failure.Failure);
        Assert.Null(failure.InnerException);
    }

    /// <summary>Sends the command to a server that answers 200 and fails while its body is read.</summary>
    /// <param name="error">The exception the read of the body throws.</param>
    /// <returns>The failure the client throws.</returns>
    private static async Task<OpenSrsApiException> FailedBodyReadAsync(Exception error)
    {
        var handler = new DelegateHandler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new FailingStream(error)) }));
        var logger = new RecordingLogger();
        var client = new OpenSrsApiClient(new StubPanelTransport(handler), logger);

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => client.SendAsync(Connection, Command, CancellationToken.None));

        Assert.Single(logger.Messages);
        Assert.All(logger.Messages, line => Assert.DoesNotContain(SecretKey, line, StringComparison.Ordinal));
        return failure;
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
