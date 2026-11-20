using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>One command the plugin sent to the fake OpenSRS, captured for assertions.</summary>
/// <param name="Action">The value of the <c>action</c> item, for example <c>LOOKUP</c>.</param>
/// <param name="Target">The value of the <c>object</c> item.</param>
/// <param name="Attributes">The attributes of the command; empty when it has none.</param>
/// <param name="Username">The value of the <c>X-Username</c> header.</param>
/// <param name="Signature">The value of the <c>X-Signature</c> header.</param>
/// <param name="Body">The document exactly as it was sent.</param>
/// <param name="Address">The address the request was sent to.</param>
internal sealed record FakeRequest(
    string Action,
    string Target,
    OpenSrsAssoc Attributes,
    string Username,
    string Signature,
    string Body,
    Uri Address);
