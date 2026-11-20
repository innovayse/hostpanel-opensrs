using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Tests the connection with a command that changes nothing: the read of the balance of the reseller account.
/// </summary>
internal sealed class OpenSrsConnectionTester
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>
    /// Where the response code of a failed test is recorded. It is the plugin's logger, which the base class hands over
    /// as a non-generic <see cref="ILogger"/>, so the category stays the plugin's.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsConnectionTester"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="logger">Where the response code of a failed test is recorded.</param>
    public OpenSrsConnectionTester(IOpenSrsApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>
    /// Tests the connection. It does not throw for a registrar that cannot be reached: that is its answer.
    /// </summary>
    /// <param name="context">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The outcome; the version and the count are not known to OpenSRS' balance answer and stay empty.
    /// </returns>
    public async Task<PanelConnectionTestResult> TestAsync(RegistrarTestConnectionContext context, CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var reply = await _api.SendAsync(connection, OpenSrsCommands.Balance(), ct);
            if (reply.IsOk)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            _logger.LogWarning(
                "The OpenSRS connection test was answered with response code {ResponseCode}.",
                reply.ResponseCode);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
        catch (OpenSrsApiException ex) when (ex.Failure == OpenSrsApiFailure.Authentication)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (OpenSrsApiException ex)
        {
            _logger.LogWarning("The OpenSRS connection test failed ({Failure}).", ex.Failure);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
