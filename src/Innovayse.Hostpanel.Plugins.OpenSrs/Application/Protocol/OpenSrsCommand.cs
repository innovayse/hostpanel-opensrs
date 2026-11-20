using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>One command to OpenSRS: what to do, to which kind of object, with which attributes.</summary>
/// <param name="Action">The command.</param>
/// <param name="Target">The object the command acts on.</param>
/// <param name="Attributes">
/// The attributes, or <see langword="null"/> for a command that takes none. They can hold secrets and print only their
/// count.
/// </param>
internal sealed record OpenSrsCommand(OpenSrsAction Action, OpenSrsObject Target, OpenSrsAssoc? Attributes);
