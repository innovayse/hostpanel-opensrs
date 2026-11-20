using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>The attributes of a <c>modify</c> command while the command is assembled.</summary>
internal sealed class OpenSrsModification
{
    /// <summary>The attributes so far.</summary>
    private readonly OpenSrsAssoc _attributes;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsModification"/> class.</summary>
    /// <param name="attributes">The attributes so far.</param>
    public OpenSrsModification(OpenSrsAssoc attributes)
    {
        _attributes = attributes;
    }

    /// <summary>Adds an attribute.</summary>
    /// <param name="key">The name of the attribute.</param>
    /// <param name="value">The value of the attribute.</param>
    /// <returns>The modification with the attribute added.</returns>
    public OpenSrsModification With(string key, OpenSrsValue value)
    {
        return new OpenSrsModification(_attributes.With(key, value));
    }

    /// <summary>Turns the modification into the command.</summary>
    /// <returns>The <c>modify</c> command.</returns>
    public OpenSrsCommand ToCommand()
    {
        return new OpenSrsCommand(OpenSrsAction.Modify, OpenSrsObject.Domain, _attributes);
    }
}
