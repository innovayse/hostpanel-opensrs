using System.Net;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>
/// Fail closed: what the plugin does not know is never reported as done and never as a final refusal.
/// </summary>
public sealed class OpenSrsFailClosedTests
{
    /// <summary>
    /// A code the plugin does not classify, where the plugin looks at what the registrar holds, throws.
    /// </summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(300)]
    [InlineData(310)]
    [InlineData(400)]
    [InlineData(465)]
    [InlineData(702)]
    [InlineData(999)]
    public async Task Operation_UnclassifiedAnswerWhileLooking_Throws(int code)
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "GET"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(code, false, null))
            : null;
        var flag = new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), true);

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetAutoRenewAsync(flag, CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>
    /// A change that OpenSRS answers with a code the plugin does not classify throws, and is not reported as done.
    /// </summary>
    [Fact]
    public async Task Change_UnclassifiedAnswer_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(400, false, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetRegistrarLockAsync(
                new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), false),
                CancellationToken.None));
    }

    /// <summary>A transport failure, an HTTP error and a document that is not of the protocol each throw.</summary>
    [Fact]
    public async Task Operation_TransportProblems_Throw()
    {
        var context = new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), true);
        var down = OpenSrsHarness.WithHeldDomain();
        down.Server.Override = _ => throw new HttpRequestException("down");
        var error = OpenSrsHarness.WithHeldDomain();
        error.Server.Override = _ => FakeAnswer.Status(HttpStatusCode.ServiceUnavailable);
        var html = OpenSrsHarness.WithHeldDomain();
        html.Server.Override = _ => FakeAnswer.Ok("<html>maintenance</html>");

        Assert.Equal(
            OpenSrsApiFailure.Transport,
            (await Assert.ThrowsAsync<OpenSrsApiException>(
                () => down.Plugin.SetAutoRenewAsync(context, CancellationToken.None))).Failure);
        Assert.Equal(
            OpenSrsApiFailure.HttpStatus,
            (await Assert.ThrowsAsync<OpenSrsApiException>(
                () => error.Plugin.SetAutoRenewAsync(context, CancellationToken.None))).Failure);
        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            (await Assert.ThrowsAsync<OpenSrsApiException>(
                () => html.Plugin.SetAutoRenewAsync(context, CancellationToken.None))).Failure);
    }

    /// <summary>A successful answer that lacks a field the plugin needs throws instead of guessing the state.</summary>
    [Fact]
    public async Task Operation_AnswerWithoutTheNeededField_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "GET"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, OpenSrsAssoc.Empty.With("sponsoring_rsp", "1")))
            : null;

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetAutoRenewAsync(
                new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), true),
                CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }

    /// <summary>
    /// A holding answer that cannot be read is not taken for "not held": the reseller might hold the domain.
    /// </summary>
    [Fact]
    public async Task Operation_HoldingAnswerWithoutTheOwnerFlag_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "GET"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), CancellationToken.None));
    }

    /// <summary>A cancelled call is cancelled and is not reported as anything else.</summary>
    [Fact]
    public async Task Operation_Cancelled_ThrowsOperationCanceled()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), source.Token));
    }
}
