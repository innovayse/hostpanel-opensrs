using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Protocol;

/// <summary>The value tree of the protocol and the secrets it can hold.</summary>
public sealed class OpenSrsValueTests
{
    /// <summary>A text converts to a scalar, so a command reads without wrapping.</summary>
    [Fact]
    public void ImplicitConversion_FromText_MakesAScalar()
    {
        OpenSrsValue value = "text";

        Assert.Equal("text", Assert.IsType<OpenSrsScalar>(value).Text);
    }

    /// <summary>Adding an item makes a copy and leaves the original alone; adding the same name replaces it.</summary>
    [Fact]
    public void With_AddsOnACopy_AndReplacesBySameName()
    {
        var first = OpenSrsAssoc.Empty.With("a", "1");
        var second = first.With("b", "2").With("a", "3");

        Assert.Single(first.Items);
        Assert.Equal("1", first.Text("a"));
        Assert.Equal(2, second.Items.Count());
        Assert.Equal("3", second.Text("a"));
    }

    /// <summary>A read of a missing item, or of an item of another kind, answers nothing.</summary>
    [Fact]
    public void Readers_MissingOrOtherKind_AnswerNull()
    {
        var assoc = OpenSrsAssoc.Empty.With("text", "x").With("inner", OpenSrsAssoc.Empty);

        Assert.Null(assoc.Text("missing"));
        Assert.Null(assoc.Text("inner"));
        Assert.Null(assoc.Assoc("text"));
        Assert.Null(assoc.List("inner"));
        Assert.NotNull(assoc.Assoc("inner"));
    }

    /// <summary>No value prints its content: a scalar can be a password, a code or a contact detail.</summary>
    [Fact]
    public void ToString_AnyValue_NeverPrintsTheContent()
    {
        const string secret = "SYNTHETIC-SECRET";
        var tree = OpenSrsAssoc.Empty
            .With("password", secret)
            .With("list", new OpenSrsList([new OpenSrsScalar(secret)]));

        Assert.DoesNotContain(secret, tree.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(secret, new OpenSrsScalar(secret).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            secret,
            new OpenSrsList([new OpenSrsScalar(secret)]).ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            secret,
            new OpenSrsCommand(OpenSrsAction.Get, OpenSrsObject.Domain, tree).ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(secret, new OpenSrsReply(true, 200, tree).ToString(), StringComparison.Ordinal);
    }

    /// <summary>The connection prints neither the key nor the user name.</summary>
    [Fact]
    public void Connection_ToString_HidesTheKeyAndTheUserName()
    {
        var connection = new OpenSrsConnection(
            "person@example.test",
            "SYNTHETIC-KEY",
            new Uri("https://api.example.test/"),
            true);

        var text = connection.ToString();

        Assert.DoesNotContain("SYNTHETIC-KEY", text, StringComparison.Ordinal);
        Assert.DoesNotContain("person@example.test", text, StringComparison.Ordinal);
        Assert.Contains("api.example.test", text, StringComparison.Ordinal);
    }
}
