# Hostpanel OpenSRS plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Discord](https://discord.gg/NfqTkyTgD)

A domain registrar plugin for [Hostpanel](https://github.com/innovayse/hostpanel), published by Innovayse. It sells and
manages domains through the OpenSRS reseller XML API. It is an external plugin: a separate .NET class library that
references only the published `Hostpanel.Sdk` package and sends every request through the host's `IPanelTransport`.

- Plugin id: `opensrs`, type `Registrar`, manifest version 2, capability `registrarOperations`.
- SDK: `Hostpanel.Sdk` **3.7.0** from nuget.org, pinned in `Directory.Packages.props`. 3.6.0 was the first version with
  the registrar operations contract (`IRegistrarOperationsPlugin`); 3.7.0 adds the HTTP helper (`PluginHttp`) and the
  secret mask (`SecretMask`) this plugin uses.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

The reference of a domain is its normalized name (lower case, ASCII, an internationalized name in punycode),
because OpenSRS addresses every domain by name. Before it acts, each operation reads what OpenSRS holds, so a repeat
after a lost answer finds the first attempt and answers `AlreadyApplied`.

| Host operation | OpenSRS command | Notes |
|---|---|---|
| Check availability | `LOOKUP` | A taken name, a name waiting at an asynchronous registry and a registry premium name are not available. A top level domain OpenSRS does not service is refused as `TldNotSupported`. |
| Register | `GET` (`all_info`), `LOOKUP`, `GET_ORDERS_BY_DOMAIN`, `SW_REGISTER` | A domain the reseller already holds is `AlreadyApplied`. Before it orders, the plugin looks for a pending order of the kind `new` for the name in `GET_ORDERS_BY_DOMAIN`, and answers `AlreadyApplied` and asks to be polled when it finds one. This matters because an order that OpenSRS forces into its pending queue (`forced_pending`) does not take the name: the call throws, the lookup of the retry still says available, and only the list of orders shows the order the first attempt left. The order is carried out at once (`handle` is `process`). A new registrant profile is created for each order with a random user name and password that are never stored, logged or returned. An order accepted for an asynchronous registry asks to be polled, and a repeat finds that pending order the same way. An order that is forced into the pending queue is never reported as done. Premium names are refused as unavailable, because the plugin cannot confirm their price. A contact with a character XML cannot carry is refused as `ContactInvalid`, and a nameserver list with a blank entry or such a character as `NameserverInvalid`, before anything is sent. |
| Transfer in | `GET`, `CHECK_TRANSFER`, `SW_REGISTER` | `GET` runs first: a domain the reseller already holds is `AlreadyApplied`. Then `CHECK_TRANSFER`: a transfer under way is `AlreadyApplied`, and a domain that `transferrable` says cannot be moved is refused as `TransferNotAllowed` before anything is ordered. An accepted transfer asks to be polled. A contact with a character XML cannot carry is refused as `ContactInvalid`, and such an authorization code as `TransferNotAllowed`, before anything is sent. |
| Renew | `GET`, `RENEW` | Renews only when the expiry OpenSRS holds is below the expiry the host sent plus the years; otherwise `AlreadyApplied`. The renewal names the year of the expiry the host sent as `currentexpirationyear`, so the registry refuses a second renewal of the same year (555), which the plugin reports as `AlreadyApplied` only when the expiry it reads again agrees. **When the host sends no expiry** the plugin can only name the year it has just read, the registry has nothing to compare with, and a repeat after a lost answer renews again and charges again. A host that wants the guarantee must send the expiry it holds. |
| Check a pending order | `GET`, `GET_ORDERS_BY_DOMAIN`, `CHECK_TRANSFER` | Active when the reseller holds the domain. Otherwise it asks for the orders first, and is still polling while an order of the kind `new` or `transfer` waits; only when none waits does it ask `CHECK_TRANSFER`, and it is still polling while a transfer is under way. Otherwise not found. A plain registration that waits never meets `CHECK_TRANSFER`. |
| Cancel a transfer | `CHECK_TRANSFER`, `CANCEL_TRANSFER` | Only a transfer that waits for the owner can be cancelled; one that waits further is refused as `TransferNotAllowed`. |
| Prepare an outgoing transfer | `GET` (`status`), `MODIFY` (`status`) | Unlocks the domain. A top level domain without a lock counts as prepared. |
| Read the authorization code | `GET` (`domain_auth_info`) | A domain with no code is `NotSupported`. The code is a secret and prints as `***`. |
| Set nameservers | `GET`, `ADVANCED_UPDATE_NAMESERVERS` | Replaces the whole list; the same list, in the same order, is `AlreadyApplied`. An empty list, a blank entry or an entry with a character XML cannot carry is refused as `NameserverInvalid` before anything is sent. |
| Auto renew | `GET`, `MODIFY` (`expire_action`) | Switching it on clears the flag that lets the domain expire silently; the answer "nothing to do" (220) is `AlreadyApplied`. |
| WHOIS privacy | `GET` (`whois_privacy_state`), `MODIFY` | A state OpenSRS is already switching to counts as reached. |
| Registrar lock | `GET` (`status`), `MODIFY` (`status`) | A top level domain without a lock is `NotSupported`; a lock that cannot be changed now is refused. |
| Read the contact | `GET` (`all_info`) | The owner contact. |
| Set the contact | `GET`, `MODIFY` (`contact_info`) | Writes the owner contact and the administrative and billing contacts with it, and reads the outcome OpenSRS reports for the domain, not only the outcome of the call. A contact with a character XML cannot carry is refused as `ContactInvalid` before anything is sent. |
| Test the connection | `GET_BALANCE` | Changes nothing. Wrong key: `AuthenticationFailed`. Anything else that fails: `Unreachable`. The version and the count are not known to OpenSRS' answer and stay empty. |

### Fail closed

A refusal is an outcome only when the response code, or a structured item of the answer, gives it a clear meaning for
the kind of command; the text of an answer is never read, because it can echo what was sent. Every other answer throws,
so the host retries: an unlisted code, a transient code (rate limits, busy registry, timeouts), a transport failure, an
HTTP status other than 200, an exchange that ended at an address that is not an OpenSRS host, a document that is not of
the protocol, an answer that lacks a field the plugin needs, and a wrong key on any operation but the connection test.
"The domain is not the reseller's" is decided only from an `all_info` answer that says `sponsoring_rsp` is 0, or from
the codes 480 or 701 on that query, never from an unknown code. The code 465 is generic invalid data and the published
pages disagree about it, so it is a refusal in no scope and is not taken for "not held": the call throws.

### Input that cannot be sent

An input fault that no retry can mend is found before anything is sent and answered as a refusal, so the host does not
repeat the call for ever:

- a contact, a nameserver or an authorization code with a character an XML document cannot carry (a control character,
  a lone surrogate): `ContactInvalid`, `NameserverInvalid` or `TransferNotAllowed`;
- a blank nameserver, on a registration and on a change of the nameservers alike: `NameserverInvalid`;
- a reseller user name that is not printable ASCII, so it cannot be a header value: the account is refused as
  `AccessDenied`, like an account with no user name.

### Not implemented

- **DNS records** (read, add, update, delete) answer `NotSupported`. The OpenSRS zone commands carry no TTL per record
  and replace the whole zone, so a safe read-modify-write needs the behaviour of a real zone checked first. The DNS
  management switch (`IRegistrarDnsManagementPlugin`) is left out for the same reason: it is only useful with the
  records.
- **The price list** answers `NotSupported`: OpenSRS prices one domain at a time (`GET_PRICE`) and has no list per top
  level domain.
- **E-mail forwarding** (`IRegistrarEmailForwardingPlugin`) and **WHOIS lookup** (`IRegistrarWhoisPlugin`) are not
  implemented: the OpenSRS domain API has no command for either, and the plugin does not fake one. The manifest lists
  only `registrarOperations`, which `PluginManifestTests` compares with the interfaces the class implements.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `username` | text | yes | The reseller user name. |
| `api_key` | secret | yes | The API key of the reseller account. Stored encrypted by the host and never logged. |
| `api_url` | url | no | Leave empty for the OpenSRS API. Only an absolute `https` address of an OpenSRS host on the port of its API (55443), with no user information, query or fragment, is accepted: the live API (`rr-n1-tor.opensrs.net`) or the test API (`horizon.opensrs.net`), so the contacts and authorization codes never go anywhere else. Any other address refuses the account as `AccessDenied`. |
| `test_mode` | boolean | no | Sends every call to the OpenSRS test environment. A test mode account never reaches the live host, even when the saved address names it: such a call is refused as `AccessDenied`. |

An account with no user name, no key or an unusable address is refused as `AccessDenied` and nothing is sent. The live
API accepts calls only from an address the reseller has allowed in the OpenSRS control panel; the test API needs no
allow list.

## Install

1. Download the signed ZIP from the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey`. A package signed with an unknown key is refused.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the OpenSRS card, enter the credentials, turn test mode on first, save and enable.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.OpenSrs.sln
dotnet build Innovayse.Hostpanel.Plugins.OpenSrs.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.OpenSrs.sln -c Release
```

The tests run against a stateful fake of the OpenSRS reseller account behind a fake HTTP handler, so they need no
network and no credentials. They run the `RegistrarContract` checks of the SDK (every idempotency promise, reads,
unknown domains, the connection test and secrets) and cover the signature, the XML written and read (escaping, the
document type declaration, hostile documents), the fail closed rules, the secrets rules, the layer rules, and that
`plugin.json`, the icon and the listing images read and agree with the code.

Layout:

```
src/Innovayse.Hostpanel.Plugins.OpenSrs/
  Domain/            domain names, the value tree of the protocol, commands, replies, response codes, limits, enums
  Application/       OpenSrsRegistrarPlugin (the entry point), the operations it orchestrates, Interfaces/ (the port)
  Infrastructure/    OpenSrsApiClient, Xml/ (the document written and read, the signature)
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json
screenshots/         the listing images, 1600 by 1000, shipped in the package
design/              the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.OpenSrs.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                             the house rules for this repository (start with rules/README.md)
.github/workflows/                                 ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.

1. Raise `<Version>` in the project file and `version` in `plugin.json` to the same number, and add a `CHANGELOG.md`
   section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the
   marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main` once `ci.yml` (build with warnings as errors, tests, package check) is green.
3. Create the tag `vX.Y.Z` on the merged commit and push the tag. `release.yml` checks that the tag, the project
   version and the manifest version agree, builds and tests, then waits for a reviewer to approve the `release`
   environment.
4. After approval it stages the assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg` and the `screenshots/`
   images (no SDK or host assembly), signs the folder with the Hostpanel `PluginSigner`, zips it as
   `hostpanel-opensrs-X.Y.Z.zip` and publishes a GitHub release with the zip and its SHA-256.
5. The `publish` job then uploads that same zip, downloaded from the GitHub release, to the plugin marketplace
   (`POST /v1/plugins/opensrs/versions`).

One-time setup by the repository owner: the environment `release` with required reviewers and deployment tags limited
to `v*`, the environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`, the environment secret
`HOSTPANEL_PLUGINS_API_KEY`, the variable `HOSTPANEL_SIGNER_REF` (a full commit SHA of the public Hostpanel
repository, never a branch) and the variable `HOSTPANEL_PLUGINS_API_URL` (an `innovayse.com` https origin). The plugin
id `opensrs` must already exist under the official publisher before the first upload. `release.yml` documents each
name and refuses to run without them.

## Assumptions to verify in the test environment

The behaviour follows the published OpenSRS API reference (https://domains.opensrs.guide) and has been tested only
against a fake that follows the same reference. Confirm it on the OpenSRS test environment before going live:

- **Document type.** OpenSRS answers start with `<!DOCTYPE OPS_envelope SYSTEM 'ops.dtd'>`, and the reference shows
  three spellings of it. The parser prohibits every document type declaration; the plugin recognizes only these
  spellings, with no internal subset, and takes the declaration off the text first. A different declaration makes
  every call fail as malformed.
- **Where `domain` goes in a `get`.** The parameter table puts it in `attributes`, and some examples also put it at
  the top level. The plugin sends it in `attributes` only.
- **Port.** The published reference gives port 55443 for both the live and the test API, and the plugin accepts that
  port only, in a saved address and in the address an exchange ended at. A proxy in front of OpenSRS on another port is
  refused as an address that is not an OpenSRS host.
- **Response codes.** The plugin maps only the codes below, from the published list, where the meaning is clear for
  the kind of command: 440 insufficient funds; 420, 470 and 599 contact rejected; 485 domain taken (registration); 487
  and 552 transfer not allowed; 701 top level domain not serviced; 555 already renewed; 410 reseller not
  authenticated; 220 nothing to do. The code 465 is mapped in no scope: its meaning depends on the command, and the
  renewal page lists "domain already renewed" as 465 while the code list says 555 (only 555 is trusted), so an answer
  with 465 throws and the host retries. The code 480 is not mapped on a renewal, because a renewal runs only after
  the domain was found. A wrong authorization code on a transfer has no code in the published list, so there is no
  `EppCodeInvalid` refusal: such an answer throws. A wrong guess here turns a refusal into a thrown exception, never
  into a false success.
- **A domain that is not the reseller's** answers `all_info` with `sponsoring_rsp` 0, or one of the codes 480 or 701.
- **Times.** OpenSRS does not state the time zone of `expiredate`; it is read as UTC. The renewal check compares dates
  the plugin itself read, so a constant offset does not break it.
- **Contacts.** Phone numbers, countries and states are passed on as the host stores them; OpenSRS judges the formats
  (420 when the phone number is wrong). OpenSRS wants `+<country code>.<number>`. A contact change is also applied to
  the administrative and billing contacts, and a transfer sets `change_contact` so the contact is applied when it
  completes.
- **Registrant profiles.** Each registration and transfer sends a random `reg_username` and `reg_password` (20
  characters of letters and digits for the password) and uses the reseller's own technical contact
  (`custom_tech_contact` 0).
- **Orders.** A pending order is recognized by the statuses `pending`, `waiting`, `pending_fax` and
  `ca_owner_approval` in `GET_ORDERS_BY_DOMAIN`, and counts only when its `type` is `new` (a registration) or
  `transfer`, and its `domain` is the domain asked about. A waiting order that lacks either item cannot be told from
  the one asked about, so the call throws. A registration answered with 250 or with `async_reason` is treated as
  pending.
- **A pending registration.** The check on a pending order asks for the orders first, and asks `CHECK_TRANSFER` only
  when no order of the kind `new` or `transfer` waits. The plugin assumes `CHECK_TRANSFER` answers a success with a
  `status` for a domain that has no transfer. If OpenSRS answers an error code there, the poll of a domain that is
  neither held nor ordered throws until the domain arrives.
- **Settings.** The setting keys `username`, `api_key`, `api_url` and `test_mode` are mapped by the host to the account
  name, the key, the address and the test mode of `RegistrarConnection`. The mapping lives in the host and was not
  available while this plugin was written. The `ClientIp` member is not used: OpenSRS takes no address in the request.

## Security

- The API key is a `Secret` setting, kept out of logs, exception messages, request addresses and `ToString`. It signs
  each command (MD5, as the protocol prescribes, over HTTPS) and is never sent.
- The authorization code and the contact are personal data or secrets: they print as `***` through the SDK records,
  and no exception message or log line holds them. A log line names the command and a number, never a domain, a
  contact or the text of an answer.
- Every text is escaped by the XML writer. Answers are read with document type declarations prohibited, a size limit
  and a depth limit; a document that does not match the protocol is refused. The size limit holds for an answer that
  declares its length and for one that does not.
- The host's client may follow a redirect, and a followed redirect has posted the headers and the body to the new
  address already. The plugin therefore reads an answer only when the exchange ended at an `https` address of an
  OpenSRS host, on the port of its API, with no user information or query; otherwise the call fails without keeping
  the address.
- The plugin bounds each call with `PluginHttp`: 30 seconds for the headers and again for the body. A deadline that
  passes, a refused or dropped connection, or an I/O error while the answer is read ends the call as a transport
  failure that keeps no inner exception, and the host retries.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.

## Brand assets

The OpenSRS mark in `src/Innovayse.Hostpanel.Plugins.OpenSrs/assets/icon.svg` is the mark published on opensrs.com as
the site icon, and the OpenSRS logo in the cover and the screenshots (`design/`) is the lockup from the site's own
social image on opensrs.com, with the shapes and colours of both unaltered. Only the `role`, the `title` and the
`viewBox` were added to the icon, and the lockup is shown on the dark blue of that image so its white part stays
visible. The OpenSRS name and logo belong to their owner. They are used here only to identify the integration, and
they do not mean that their owner endorses this plugin. The licence of this repository does not cover them.
