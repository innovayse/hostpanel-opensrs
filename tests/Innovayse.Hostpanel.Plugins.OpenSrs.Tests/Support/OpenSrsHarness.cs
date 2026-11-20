using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// Builds the plugin the way the host does, over the fake OpenSRS, and holds the values the tests send.
/// </summary>
internal sealed class OpenSrsHarness
{
    /// <summary>The domain the tests hold unless they say otherwise.</summary>
    public const string Held = "held.example";

    /// <summary>A contact with synthetic data, in the form the host stores it.</summary>
    public static readonly RegistrarContact SampleContact = new(
        "Example",
        "Person",
        null,
        "person@example.test",
        "+1.5550100",
        "1 Example Street",
        null,
        "Example City",
        "Example State",
        "00000",
        "US");

    /// <summary>Initializes a new instance of the <see cref="OpenSrsHarness"/> class over a fake OpenSRS.</summary>
    /// <param name="server">The fake OpenSRS.</param>
    public OpenSrsHarness(FakeOpenSrsServer server)
    {
        Server = server;
        Logger = new RecordingLogger();
        Plugin = new OpenSrsRegistrarPlugin(
            new ConfigurationBuilder().Build(),
            Logger,
            new StubPanelTransport(server));
    }

    /// <summary>Gets the fake OpenSRS.</summary>
    public FakeOpenSrsServer Server { get; }

    /// <summary>Gets the logger the plugin writes to.</summary>
    public RecordingLogger Logger { get; }

    /// <summary>Gets the plugin under test.</summary>
    public OpenSrsRegistrarPlugin Plugin { get; }

    /// <summary>Builds a harness over a fake that holds one domain.</summary>
    /// <returns>The harness; its fake holds <see cref="Held"/>.</returns>
    public static OpenSrsHarness WithHeldDomain()
    {
        var server = new FakeOpenSrsServer();
        server.AddDomain(Held);
        return new OpenSrsHarness(server);
    }

    /// <summary>Builds the real API client over a fake OpenSRS, as the plugin builds it over the host's transport.</summary>
    /// <param name="server">The fake OpenSRS.</param>
    /// <returns>The client.</returns>
    public static OpenSrsApiClient Api(FakeOpenSrsServer server)
    {
        return new OpenSrsApiClient(
            new StubPanelTransport(server),
            new PluginHttp(TimeProvider.System),
            NullLogger.Instance);
    }

    /// <summary>Builds the connection the plugin resolves from the account of <see cref="Connection"/>.</summary>
    /// <returns>The connection to the test API.</returns>
    public static OpenSrsConnection ResolvedConnection()
    {
        return OpenSrsConnections.From(Connection())
            ?? throw new InvalidOperationException("The sample account is usable.");
    }

    /// <summary>Builds the account the host sends with a call.</summary>
    /// <param name="key">The API key, or <see langword="null"/> for an account with none.</param>
    /// <param name="testMode">Whether the account asks for the sandbox.</param>
    /// <param name="apiUrl">The saved address, or <see langword="null"/>.</param>
    /// <returns>The account.</returns>
    public static RegistrarConnection Connection(
        string? key = FakeOpenSrsServer.Key,
        bool testMode = true,
        string? apiUrl = null)
    {
        return new RegistrarConnection(FakeOpenSrsServer.Username, key, apiUrl, null, testMode);
    }

    /// <summary>Names a domain the way the host does after it registered or transferred it in.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The domain.</returns>
    public static RegistrarDomain Domain(string name = Held)
    {
        return new RegistrarDomain(name, name);
    }

    /// <summary>Builds the context of an operation that needs the account and the domain.</summary>
    /// <param name="name">The name of the domain.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext DomainContext(string name = Held)
    {
        return new RegistrarDomainContext(Connection(), Domain(name));
    }
}
