using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// The one table that maps the closed sets of the plugin to the words OpenSRS uses for them on the wire.
/// </summary>
internal static class OpenSrsWireNames
{
    /// <summary>Names a command.</summary>
    /// <param name="action">The command.</param>
    /// <returns>The value of the <c>action</c> item.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="action"/> is not a defined command.</exception>
    public static string For(OpenSrsAction action)
    {
        return action switch
        {
            OpenSrsAction.Lookup => "LOOKUP",
            OpenSrsAction.SwRegister => "SW_REGISTER",
            OpenSrsAction.Renew => "RENEW",
            OpenSrsAction.Get => "GET",
            OpenSrsAction.Modify => "MODIFY",
            OpenSrsAction.CheckTransfer => "CHECK_TRANSFER",
            OpenSrsAction.CancelTransfer => "CANCEL_TRANSFER",
            OpenSrsAction.GetBalance => "GET_BALANCE",
            OpenSrsAction.AdvancedUpdateNameservers => "ADVANCED_UPDATE_NAMESERVERS",
            OpenSrsAction.GetOrdersByDomain => "GET_ORDERS_BY_DOMAIN",
            OpenSrsAction.GetDnsZone => "GET_DNS_ZONE",
            OpenSrsAction.SetDnsZone => "SET_DNS_ZONE",
            OpenSrsAction.GetDomainsByExpireDate => "GET_DOMAINS_BY_EXPIREDATE",
            OpenSrsAction.NameSuggest => "NAME_SUGGEST",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a command of the plugin."),
        };
    }

    /// <summary>Names the object of a command.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The value of the <c>object</c> item.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not a defined object.</exception>
    public static string For(OpenSrsObject target)
    {
        return target switch
        {
            OpenSrsObject.Domain => "DOMAIN",
            OpenSrsObject.Transfer => "TRANSFER",
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Not an object of the plugin."),
        };
    }

    /// <summary>Names a kind of data a <c>get</c> command reads.</summary>
    /// <param name="type">The kind of data.</param>
    /// <returns>The value of the <c>type</c> attribute.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is not a defined kind.</exception>
    public static string For(OpenSrsGetType type)
    {
        return type switch
        {
            OpenSrsGetType.AllInfo => "all_info",
            OpenSrsGetType.DomainAuthInfo => "domain_auth_info",
            OpenSrsGetType.Status => "status",
            OpenSrsGetType.WhoisPrivacyState => "whois_privacy_state",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a kind of data of the plugin."),
        };
    }

    /// <summary>Names a kind of data a <c>modify</c> command changes.</summary>
    /// <param name="data">The kind of data.</param>
    /// <returns>The value of the <c>data</c> attribute.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="data"/> is not a defined kind.</exception>
    public static string For(OpenSrsModifyData data)
    {
        return data switch
        {
            OpenSrsModifyData.ContactInfo => "contact_info",
            OpenSrsModifyData.ExpireAction => "expire_action",
            OpenSrsModifyData.Status => "status",
            OpenSrsModifyData.WhoisPrivacyState => "whois_privacy_state",
            _ => throw new ArgumentOutOfRangeException(nameof(data), data, "Not a kind of data of the plugin."),
        };
    }
}
