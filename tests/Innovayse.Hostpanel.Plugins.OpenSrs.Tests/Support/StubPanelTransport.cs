using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// The host's transport as the plugin sees it: a client with no base address, wired to a stand-in handler that names
/// the request on every answer, as the network handler does.
/// </summary>
internal sealed class StubPanelTransport : IPanelTransport
{
    /// <summary>The handler every client sends its requests to.</summary>
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes a new instance of the <see cref="StubPanelTransport"/> class.</summary>
    /// <param name="handler">The handler every client sends its requests to.</param>
    public StubPanelTransport(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(new OriginHandler(_handler), disposeHandler: false);
    }
}
