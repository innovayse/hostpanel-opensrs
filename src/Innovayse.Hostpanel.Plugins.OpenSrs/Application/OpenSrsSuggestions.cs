using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Asks OpenSRS for names that match a search term. Only a name OpenSRS offers as available is suggested; the plugin
/// does not ask for premium names, so no suggestion carries a premium price.
/// </summary>
internal sealed class OpenSrsSuggestions
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsSuggestions"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    public OpenSrsSuggestions(IOpenSrsApi api)
    {
        _api = api;
    }

    /// <summary>Suggests names for a search term.</summary>
    /// <param name="context">The account, the term, the top level domains and the limit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>At most the wanted number of suggestions, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public async Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> SuggestAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (string.IsNullOrWhiteSpace(context.Query)
            || context.Limit < 1
            || !OpenSrsCharacters.IsCarriedByXml(context.Query)
            || context.Tlds.Any(tld => !IsTld(tld)))
        {
            return Refused(RegistrarRefusalReason.Other);
        }

        if (context.Tlds.Count == 0)
        {
            return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done([]);
        }

        var maximum = Math.Min(context.Limit, OpenSrsLimits.MaxSuggestions);
        var command = OpenSrsCommands.NameSuggest(context.Query.Trim(), context.Tlds, maximum);
        var reply = await _api.SendAsync(connection, command, ct);
        var names = OpenSrsReplyReader.Suggestions(reply)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.NameSuggest, reply.ResponseCode);
        IReadOnlyList<RegistrarSuggestion> suggestions = names
            .Take(maximum)
            .Select(name => new RegistrarSuggestion(name.Value, null))
            .ToList();
        return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done(suggestions);
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refused result.</returns>
    private static ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason> Refused(
        RegistrarRefusalReason reason)
    {
        return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Tells whether a text is a top level domain without a dot: made of valid labels, so it cannot smuggle a second
    /// label or a character into the command.
    /// </summary>
    /// <param name="tld">The top level domain as the host sends it.</param>
    /// <returns><see langword="true"/> for a top level domain.</returns>
    private static bool IsTld(string tld)
    {
        return !tld.Contains('.', StringComparison.Ordinal)
            && OpenSrsDomainName.Parse("example." + tld) is { } parsed
            && parsed.Value == "example." + tld;
    }
}
