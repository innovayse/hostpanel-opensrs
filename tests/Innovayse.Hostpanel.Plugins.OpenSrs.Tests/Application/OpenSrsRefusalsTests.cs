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

    /// <summary>The codes of a refused registration that have a clear meaning give their reason.</summary>
    /// <param name="code">The response code.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData(440, RegistrarRefusalReason.InsufficientFunds)]
    [InlineData(420, RegistrarRefusalReason.ContactInvalid)]
    [InlineData(485, RegistrarRefusalReason.DomainUnavailable)]
    [InlineData(701, RegistrarRefusalReason.TldNotSupported)]
    public void For_RegisterWithClearCode_GivesItsReason(int code, RegistrarRefusalReason expected)
    {
        Assert.Equal(expected, OpenSrsRefusals.For(OpenSrsRefusalScope.Register, Refusal(code)));
    }

    /// <summary>The codes of a refused transfer in that have a clear meaning give their reason.</summary>
    /// <param name="code">The response code.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData(487, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData(552, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData(470, RegistrarRefusalReason.ContactInvalid)]
    public void For_TransferWithClearCode_GivesItsReason(int code, RegistrarRefusalReason expected)
    {
        Assert.Equal(expected, OpenSrsRefusals.For(OpenSrsRefusalScope.Transfer, Refusal(code)));
    }

    /// <summary>The codes of a refused renewal that have a clear meaning give their reason.</summary>
    /// <param name="code">The response code.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData(440, RegistrarRefusalReason.InsufficientFunds)]
    [InlineData(701, RegistrarRefusalReason.TldNotSupported)]
    public void For_RenewWithClearCode_GivesItsReason(int code, RegistrarRefusalReason expected)
    {
        Assert.Equal(expected, OpenSrsRefusals.For(OpenSrsRefusalScope.Renew, Refusal(code)));
    }

    /// <summary>The codes of a refused contact change that have a clear meaning give their reason.</summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(420)]
    [InlineData(470)]
    [InlineData(599)]
    public void For_ContactWithClearCode_GivesContactInvalid(int code)
    {
        Assert.Equal(
            RegistrarRefusalReason.ContactInvalid,
            OpenSrsRefusals.For(OpenSrsRefusalScope.Contact, Refusal(code)));
    }

    /// <summary>
    /// Code 465 depends on the command, and the published pages disagree about it, so it is a clear refusal in no
    /// scope: a wrong guess would block an order for good.
    /// </summary>
    /// <param name="scope">The kind of command.</param>
    [Theory]
    [InlineData(OpenSrsRefusalScope.Register)]
    [InlineData(OpenSrsRefusalScope.Transfer)]
    [InlineData(OpenSrsRefusalScope.Renew)]
    [InlineData(OpenSrsRefusalScope.Contact)]
    public void For_InvalidDataCodeInAnyScope_GivesNoReason(OpenSrsRefusalScope scope)
    {
        Assert.Null(OpenSrsRefusals.For(scope, Refusal(465)));
    }

    /// <summary>
    /// The reason can be chosen from a bare code, for an outcome reported inside a successful answer.
    /// </summary>
    [Fact]
    public void For_BareCode_GivesTheReasonOfTheScope()
    {
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, OpenSrsRefusals.For(OpenSrsRefusalScope.Contact, 420));
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Contact, 485));
    }

    /// <summary>A scope the plugin does not know is a fault of the caller, not a refusal.</summary>
    [Fact]
    public void For_UnknownScope_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OpenSrsRefusals.For((OpenSrsRefusalScope)99, Refusal(420)));
    }

    /// <summary>A code that means something else in a registration, or no clear thing, gives no reason.</summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(465)]
    [InlineData(300)]
    [InlineData(310)]
    public void For_RegisterWithAmbiguousOrUnknownCode_GivesNoReason(int code)
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Register, Refusal(code)));
    }

    /// <summary>
    /// A code that is not a clear one for a renewal gives no reason: 480 says the domain is not held, which a renewal
    /// has already found out before it asks, so it is not a statement about the top level domain.
    /// </summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(480)]
    [InlineData(999)]
    public void For_RenewWithAmbiguousOrUnknownCode_GivesNoReason(int code)
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Renew, Refusal(code)));
    }

    /// <summary>A code that means something else for a transfer gives no reason.</summary>
    [Fact]
    public void For_TransferWithTransientCode_GivesNoReason()
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Transfer, Refusal(400)));
    }

    /// <summary>A code that is not about contacts, in a contact change, gives no reason.</summary>
    [Fact]
    public void For_ContactWithOtherCode_GivesNoReason()
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Contact, Refusal(485)));
    }

    /// <summary>A successful answer is no refusal.</summary>
    [Fact]
    public void For_SuccessfulAnswer_GivesNoReason()
    {
        Assert.Null(OpenSrsRefusals.For(OpenSrsRefusalScope.Register, new OpenSrsReply(true, 440, OpenSrsAssoc.Empty)));
    }
}
