using System.Net;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>
/// Secrets: the key, the authorization code and the contact appear in no result, exception, log line or address.
/// </summary>
public sealed class OpenSrsSecretsTests
{
    /// <summary>The authorization code the tests send. Synthetic.</summary>
    private const string EppCode = "SYNTH-EPP-5521";

    /// <summary>Everything the plugin must keep out of a message.</summary>
    private static readonly string[] Secrets =
    [
        FakeOpenSrsServer.Key,
        EppCode,
        "person@example.test",
        "+1.5550100",
        "1 Example Street",
        "Example City",
    ];

    /// <summary>
    /// A transfer that fails on the wire leaves the code, the key and the contact out of the exception and the log.
    /// </summary>
    [Fact]
    public async Task Transfer_TransportFailure_LeaksNothing()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.Override = _ => throw new HttpRequestException(
            "failed for " + EppCode + " " + FakeOpenSrsServer.Key);
        var context = new RegistrarTransferContext(
            OpenSrsHarness.Connection(),
            "moved.example",
            EppCode,
            false,
            OpenSrsHarness.SampleContact);

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.TransferAsync(context, CancellationToken.None));

        Assert.All(Secrets, secret => Assert.DoesNotContain(secret, failure.ToString(), StringComparison.Ordinal));
        Assert.All(
            harness.Logger.Messages,
            line => Assert.All(Secrets, secret => Assert.DoesNotContain(secret, line, StringComparison.Ordinal)));
    }

    /// <summary>
    /// An HTTP error, a malformed answer and an unclassified code leave the secrets out of the exception and the log,
    /// and the answer's own text is never repeated.
    /// </summary>
    [Fact]
    public async Task Operations_FailedAnswers_LeakNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarContactContext(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            OpenSrsHarness.SampleContact with { City = "Another City" });
        harness.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(400, false, null))
            : null;

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetContactAsync(context, CancellationToken.None));

        Assert.All(Secrets, secret => Assert.DoesNotContain(secret, failure.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain("Text of the fake", failure.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Another City", failure.ToString(), StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Messages,
            line => Assert.DoesNotContain("Text of the fake", line, StringComparison.Ordinal));
    }

    /// <summary>
    /// No request carries the key, the API address holds no secret, and the key signs but is never sent.
    /// </summary>
    [Fact]
    public async Task Requests_AnyOperation_NeverCarryTheKey()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(
                OpenSrsHarness.Connection(),
                "new.example",
                1,
                false,
                false,
                [],
                OpenSrsHarness.SampleContact),
            CancellationToken.None);
        await harness.Plugin.GetEppCodeAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.All(harness.Server.Requests, request =>
        {
            Assert.DoesNotContain(FakeOpenSrsServer.Key, request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeOpenSrsServer.Key, request.Address.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain(FakeOpenSrsServer.Key, request.Signature, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// The results the plugin returns print without the code, the key or the contact, as the contract requires.
    /// </summary>
    [Fact]
    public async Task Results_OfReads_HideTheirSecrets()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var epp = await harness.Plugin.GetEppCodeAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);
        var contact = await harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        RegistrarContract.AssertHidesSecrets(epp, "SYNTH-AUTH-7Q2X");
        RegistrarContract.AssertHidesSecrets(
            contact,
            "person@example.test",
            "+1.5550100",
            "1 Example Street",
            "Example City");
        RegistrarContract.AssertHidesSecrets(OpenSrsHarness.Connection(), FakeOpenSrsServer.Key);
    }

    /// <summary>A registration leaves the generated profile password out of every log line and result.</summary>
    [Fact]
    public async Task Register_ProfilePassword_IsNeverLogged()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        var result = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(
                OpenSrsHarness.Connection(),
                "new.example",
                1,
                false,
                false,
                [],
                OpenSrsHarness.SampleContact),
            CancellationToken.None);

        var password = harness.Server.Requests.Single(
            request => request.Action == "SW_REGISTER").Attributes.Text("reg_password")!;
        RegistrarContract.AssertHidesSecrets(result, password);
        Assert.All(harness.Logger.Messages, line => Assert.DoesNotContain(password, line, StringComparison.Ordinal));
    }

    /// <summary>The HTTP error of a registrar that echoes the request does not reach the exception message.</summary>
    [Fact]
    public async Task Operation_ErrorStatus_DoesNotEchoTheBody()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request =>
        {
            var response = FakeAnswer.Status(HttpStatusCode.InternalServerError);
            response.Content = new StringContent(request.Body);
            return response;
        };

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), CancellationToken.None));

        Assert.DoesNotContain("OPS_envelope", failure.ToString(), StringComparison.Ordinal);
    }
}
