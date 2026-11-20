using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Extensions;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Extensions;

/// <summary>The helper that accepts plain success and nothing else.</summary>
public sealed class OpenSrsApiExtensionsTests
{
    /// <summary>The command every test sends.</summary>
    private static readonly OpenSrsCommand Command = OpenSrsCommands.Balance();

    /// <summary>A plain success is handed back as it is.</summary>
    [Fact]
    public async Task SendExpectingSuccessAsync_PlainSuccess_ReturnsTheReply()
    {
        var server = new FakeOpenSrsServer();

        var reply = await OpenSrsHarness.Api(server)
            .SendExpectingSuccessAsync(OpenSrsHarness.ResolvedConnection(), Command, CancellationToken.None);

        Assert.True(reply.IsOk);
        Assert.Equal(1, server.Count("GET_BALANCE"));
    }

    /// <summary>A refusal code is an answer the plugin does not classify here, so the call throws.</summary>
    [Fact]
    public async Task SendExpectingSuccessAsync_RefusalCode_ThrowsUndecided()
    {
        var server = new FakeOpenSrsServer
        {
            Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(440, false, null)),
        };

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => OpenSrsHarness.Api(server)
                .SendExpectingSuccessAsync(OpenSrsHarness.ResolvedConnection(), Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }

    /// <summary>A success flag with a code other than the plain one (here "nothing to do") is not plain success.</summary>
    [Fact]
    public async Task SendExpectingSuccessAsync_SuccessWithAnotherCode_ThrowsUndecided()
    {
        var server = new FakeOpenSrsServer
        {
            Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(220, true, null)),
        };

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => OpenSrsHarness.Api(server)
                .SendExpectingSuccessAsync(OpenSrsHarness.ResolvedConnection(), Command, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }
}
