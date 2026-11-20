# Testing

> **Required:** every member documented (tests included), every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md)

A change is finished when its tests exist and pass in the container. Tests are written with the
code, in the same change.

## The test project

`tests/Innovayse.Hostpanel.Plugins.<Name>.Tests` mirrors `src/`: `Domain/`, `Application/`,
`Infrastructure/`, plus `Architecture/` and `Support/` (fakes and sample payloads). xUnit.

| Folder | Tests | Against |
|---|---|---|
| `Domain/` | every pure rule and value type: domain names, dates, hosts, limits | nothing, pure |
| `Application/Protocol/` | the vendor's vocabulary: the value tree, commands, replies, readers of answers | nothing, pure |
| `Application/` | the plugin through its public surface, with the `RegistrarContract` checks of the SDK, the fail closed rules and the secrets rules | a stateful fake of the vendor behind a fake HTTP handler |
| `Infrastructure/` | the API client: signing, escaping, what a failure reveals, parsing of vendor payloads | a fake HTTP handler |
| `Architecture/` | the layer rules as assertions | the compiled assembly |
| root | `PluginManifestTests`, `PluginListingTests`, `ReleaseMetadataTests`: the shipped files are valid and agree with the code | the files copied beside the test assembly or read from the repository |

Test names are `Method_Scenario_Expectation`. Every test class and method carries an XML
summary.

## Rules

- **No network, ever.** A test never reaches a vendor, sandbox or not. The vendor is a fake
  `HttpMessageHandler` that records requests and answers from a small in-memory model of the vendor.
- **No mocks of our own code.** Real classes run; only the outside (the HTTP handler, the transport the
  host would hand over) is replaced by a fake. A mocking library is not used.
- **The SDK contract is checked with the SDK's own helper.** `RegistrarContract` runs against the plugin for every
  idempotency promise, for reads, for unknown domains, for the connection test and for secrets.
- **Secrets never leak.** A test asserts that a credential, an authorization code or a contact detail does not
  appear in an exception message, a log line, a printed result or a request address.
- **Fail closed is tested.** An unknown response code, a transport failure and a malformed or hostile document each
  have a test that proves the call throws and nothing is reported as done.
- **Fixtures are synthetic.** No real account, key, authorization code or contact data.

## Architecture test

`Architecture/LayerDependencyTests` reads the compiled assembly through reflection and fails
when:

- a Domain type references Application, Infrastructure, HTTP, configuration or logging types;
- an Application type other than the entry point references Infrastructure;
- an Infrastructure type references the entry point;
- a type lives outside the three layer namespaces.

The entry point (the `*RegistrarPlugin` class) is the one place that composes the layers.

## Running

Run the build and the tests inside a container with the repository's `.editorconfig` in the
build, never against a developer's mounted working tree:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```
