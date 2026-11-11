using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The reasons of refusals: chosen from the code and the kind of command, and never guessed.</summary>
public sealed class OpenSrsRefusalsTests
{
    /// <summary>Builds a refusal with a code.</summary>
    /// <param name="code">The response code.</param>
    /// <returns>The answer.</returns>
    private static OpenSrsReply Refusal(int code)
    {
        return new OpenSrsReply(false, code, OpenSrsAssoc.Empty);
    }

    /// <summary>The codes with a clear meaning give their reason for the scope.</summary>
    /// <param name="scope">The kind of command, as the number of the scope.</param>
    /// <param name="code">The response code.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData((int)OpenSrsRefusalScope.Register, 440, RegistrarRefusalReason.InsufficientFunds)]
    [InlineData((int)OpenSrsRefusalScope.Register, 420, RegistrarRefusalReason.ContactInvalid)]
    [InlineData((int)OpenSrsRefusalScope.Register, 485, RegistrarRefusalReason.DomainUnavailable)]
    [InlineData((int)OpenSrsRefusalScope.Register, 701, RegistrarRefusalReason.TldNotSupported)]
    [InlineData((int)OpenSrsRefusalScope.Transfer, 487, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData((int)OpenSrsRefusalScope.Transfer, 552, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData((int)OpenSrsRefusalScope.Transfer, 470, RegistrarRefusalReason.ContactInvalid)]
    [InlineData((int)OpenSrsRefusalScope.Renew, 440, RegistrarRefusalReason.InsufficientFunds)]
    [InlineData((int)OpenSrsRefusalScope.Renew, 480, RegistrarRefusalReason.TldNotSupported)]
    [InlineData((int)OpenSrsRefusalScope.Contact, 465, RegistrarRefusalReason.ContactInvalid)]
    [InlineData((int)OpenSrsRefusalScope.Contact, 599, RegistrarRefusalReason.ContactInvalid)]
    [InlineData((int)OpenSrsRefusalScope.Nameservers, 465, RegistrarRefusalReason.NameserverInvalid)]
    public void For_ClearCode_GivesItsReason(int scope, int code, RegistrarRefusalReason expected)
    {
        Assert.Equal(expected, OpenSrsRefusals.For((OpenSrsRefusalScope)scope, Refusal(code)));
    }

    /// <summary>
    /// A code that means something else in another kind of command, a transient code and an unlisted code give no
    /// reason.
    /// </summary>
    /// <param name="scope">The kind of command, as the number of the scope.</param>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData((int)OpenSrsRefusalScope.Register, 465)]
    [InlineData((int)OpenSrsRefusalScope.Nameservers, 435)]
    [InlineData((int)OpenSrsRefusalScope.Nameservers, 420)]
    [InlineData((int)OpenSrsRefusalScope.Contact, 485)]
    [InlineData((int)OpenSrsRefusalScope.Register, 300)]
    [InlineData((int)OpenSrsRefusalScope.Register, 310)]
    [InlineData((int)OpenSrsRefusalScope.Transfer, 400)]
    [InlineData((int)OpenSrsRefusalScope.Renew, 999)]
    public void For_AmbiguousOrUnknownCode_GivesNoReason(int scope, int code)
    {
        Assert.Null(OpenSrsRefusals.For((OpenSrsRefusalScope)scope, Refusal(code)));
    }

    /// <summary>A successful answer is no refusal.</summary>
    [Fact]
    public void For_SuccessfulAnswer_GivesNoReason()
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Register, new OpenSrsReply(true, 440, OpenSrsAssoc.Empty)));
    }
}
