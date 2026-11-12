namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// Does what the network handler of the host does and a stand-in does not: it names the request an answer belongs to,
/// unless the stand-in has named another one, as a redirect that was followed does.
/// </summary>
internal sealed class OriginHandler : DelegatingHandler
{
    /// <summary>Initializes a new instance of the <see cref="OriginHandler"/> class.</summary>
    /// <param name="inner">The stand-in that answers.</param>
    public OriginHandler(HttpMessageHandler inner)
        : base(inner)
    {
    }

    /// <summary>Sends a request to the stand-in and names the request on the answer.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer, with the request it belongs to.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        response.RequestMessage ??= request;
        return response;
    }
}
