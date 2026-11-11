using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The door every operation on a domain the reseller holds goes through. It answers the three things that are the same
/// for all of them, and only then lets the operation run: an account that is not configured is refused as
/// <see cref="RegistrarRefusalReason.AccessDenied"/>, and a domain the reseller does not hold is not found.
/// </summary>
internal sealed class OpenSrsDomainGate
{
    /// <summary>Finds the domain.</summary>
    private readonly OpenSrsDirectory _directory;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDomainGate"/> class.</summary>
    /// <param name="directory">Finds the domain.</param>
    public OpenSrsDomainGate(OpenSrsDirectory directory)
    {
        _directory = directory;
    }

    /// <summary>Runs a change on a domain the reseller holds.</summary>
    /// <param name="connection">The account of the call.</param>
    /// <param name="domain">The domain of the call.</param>
    /// <param name="change">The change, run only when the domain is held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of the change, or a refusal for an account that is not configured, or not found.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> ChangeAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<OpenSrsHeldDomain, Task<OperationResult<RegistrarRefusalReason>>> change,
        CancellationToken ct)
    {
        var resolution = await ResolveAsync(connection, domain, ct);
        if (resolution.Held is { } held)
        {
            return await change(held);
        }

        return resolution.IsDenied
            ? OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied)
            : OperationResult<RegistrarRefusalReason>.NotFound();
    }

    /// <summary>Runs a read on a domain the reseller holds.</summary>
    /// <typeparam name="T">The value the read answers.</typeparam>
    /// <param name="connection">The account of the call.</param>
    /// <param name="domain">The domain of the call.</param>
    /// <param name="read">The read, run only when the domain is held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of the read, or a refusal for an account that is not configured, or not found.</returns>
    public async Task<ValueResult<T, RegistrarRefusalReason>> ReadAsync<T>(
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<OpenSrsHeldDomain, Task<ValueResult<T, RegistrarRefusalReason>>> read,
        CancellationToken ct)
        where T : class
    {
        var resolution = await ResolveAsync(connection, domain, ct);
        if (resolution.Held is { } held)
        {
            return await read(held);
        }

        return resolution.IsDenied
            ? ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied)
            : ValueResult<T, RegistrarRefusalReason>.NotFound();
    }

    /// <summary>Resolves the connection and the domain of a call.</summary>
    /// <param name="connection">The account of the call.</param>
    /// <param name="domain">The domain of the call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domain, or why there is none.</returns>
    private async Task<OpenSrsResolution> ResolveAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(connection) is not { } resolved)
        {
            return OpenSrsResolution.Denied();
        }

        if (OpenSrsDomainName.Parse(domain.Name) is not { } name)
        {
            return OpenSrsResolution.Missing();
        }

        var info = await _directory.FindAsync(resolved, name, ct);
        return info is null ? OpenSrsResolution.Missing()
            : OpenSrsResolution.Found(new OpenSrsHeldDomain(resolved, name, info));
    }
}
