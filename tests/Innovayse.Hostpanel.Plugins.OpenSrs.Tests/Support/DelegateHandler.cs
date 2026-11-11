namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// A stand-in server whose every answer is made by a function, for
/// the tests of the client that need a raw answer or a failure.
/// </summary>
internal sealed class DelegateHandler : HttpMessageHandler
{
    /// <summary>Makes the answer to a request.</summary>
    private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _answer;

    /// <summary>Initializes a new instance of the <see cref="DelegateHandler"/> class.</summary>
    /// <param name="answer">Makes the answer to a request; it can throw to simulate a failed connection.</param>
    public DelegateHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> answer)
    {
        _answer = answer;
    }

    /// <summary>Gets the request that arrived last, with its content read before the request is disposed.</summary>
    public HttpRequestMessage? Last { get; private set; }

    /// <summary>Gets the body of the request that arrived last.</summary>
    public string LastBody { get; private set; } = string.Empty;

    /// <summary>Answers a request with the function.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Last = request;
        LastBody = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        return await _answer(request);
    }
}
