using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// What OpenSRS answered to a command. The answer carries a text too; the plugin never reads it, because the text can
/// echo what the caller sent.
/// </summary>
/// <param name="IsSuccess">Whether OpenSRS says the command succeeded.</param>
/// <param name="ResponseCode">The response code.</param>
/// <param name="Attributes">The attributes of the answer; empty when it has none. They print only their count.</param>
internal sealed record OpenSrsReply(bool IsSuccess, int ResponseCode, OpenSrsAssoc Attributes)
{
    /// <summary>Gets a value that says the command succeeded with the plain success code.</summary>
    public bool IsOk => IsSuccess && Is(OpenSrsResponseCode.Success);

    /// <summary>Tells whether the response code is the given one.</summary>
    /// <param name="code">The code to compare with.</param>
    /// <returns><see langword="true"/> when the answer carries that code.</returns>
    public bool Is(OpenSrsResponseCode code)
    {
        return ResponseCode == (int)code;
    }

    /// <summary>Tells whether the response code is one of the given ones.</summary>
    /// <param name="codes">The codes to compare with.</param>
    /// <returns><see langword="true"/> when the answer carries one of them.</returns>
    public bool IsAnyOf(params OpenSrsResponseCode[] codes)
    {
        return codes.Any(Is);
    }
}
