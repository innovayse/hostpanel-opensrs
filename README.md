# Hostpanel OpenSRS plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Discord](https://discord.gg/NfqTkyTgD)

A domain registrar plugin for [Hostpanel](https://github.com/innovayse/hostpanel), published by Innovayse. It sells and
manages domains through the OpenSRS reseller XML API. It is an external plugin: a separate .NET class library that
references only the published `Hostpanel.Sdk` package and sends every request through the host's `IPanelTransport`.

- Plugin id: `opensrs`, type `Registrar`, manifest version 2, capabilities `registrarOperations`, `registrarDomainList` and `registrarSuggestions`.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`. 3.6.0 was the first version with
  the registrar operations contract (`IRegistrarOperationsPlugin`); 3.7.0 adds the HTTP helper (`PluginHttp`) and the
  secret mask (`SecretMask`) this plugin uses. From 3.11.0 the plugin reads the contacts per role (`RoleContacts`) of the
  register, transfer and contact contexts and the extended attributes of the register and transfer contexts, and it
  answers the reason a name is not available. The manifest adds `connectionRole`
  to the settings, a 3.11.0 manifest member. From 3.12.0 the plugin implements the domain list and the suggestions, and from 3.19.0 it writes a phone number the host parsed in the form OpenSRS takes. `minHostVersion` is 0.12.0, the first host release built on 3.19.0.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`). Every Innovayse plugin repository uses the same licence.

## What it does

The reference of a domain is its normalized name (lower case, ASCII, an internationalized name in punycode),
because OpenSRS addresses every domain by name. Before it acts, each operation reads what OpenSRS holds, so a repeat
after a lost answer finds the first attempt and answers `AlreadyApplied`.

| Host operation | OpenSRS command | Notes |
|---|---|---|
| Check availability | `LOOKUP` | A taken name, a name waiting at an asynchronous registry and a registry premium name are not available. A premium name answers the reason `Other`, never the SDK reason `Premium`, because that reason means the name is available at a premium price. A top level domain OpenSRS does not service is refused as `TldNotSupported`. |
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
| Set the contact | `GET`, `MODIFY` (`contact_info`) | Writes the owner contact and replaces the administrative and billing contacts too when they differ (a role without a contact of its own gets the owner contact; the technical contact is left as it is unless the host sends one), and reads the outcome OpenSRS reports for the domain, not only the outcome of the call. A contact with a character XML cannot carry is refused as `ContactInvalid` before anything is sent. |
| Read the DNS records | `GET`, `GET_DNS_ZONE` | The records of the zone, with the zone itself as `@` and a TTL of 0, because OpenSRS keeps no TTL per record. A zone that holds a record type other than A, AAAA, CNAME, MX, SRV and TXT, or a record that lacks a field of its type, is not read: the call throws, so the zone is never written back without it. |
| Add, update or delete a DNS record | `GET`, `GET_DNS_ZONE`, `SET_DNS_ZONE` | OpenSRS replaces the whole zone on a write, so the plugin reads the zone, changes it in memory and writes it back whole. A zone that is already as wanted is `AlreadyApplied` and is not written. An update names the old record by type, host, value and priority; a record found in neither form is `NotFound`. A record that does not fit its type (a blank value, a mail or service record without a priority, a service value that is not `weight port target`, a character XML cannot carry) is refused as `DnsRecordInvalid` before anything is sent, and a delegation (NS) record is `NotSupported`. A domain whose answer says `nameservers_ok` is 0 does not use the OpenSRS DNS nameservers, so a change would show nothing: it is refused as `Other` and the zone is not written. The service locator record keeps its weight and port in the value of the host, written `weight port target`. |
| List the domains | `GET_DOMAINS_BY_EXPIREDATE` | One page per call; the cursor is the page number. OpenSRS has no plain list, so the plugin asks for the expiry dates from 400 days back to ten years ahead, which covers every domain the reseller holds. The reference of a domain is its name. An answer without the paging flag, or an entry without a name or a date, throws, so a domain is never dropped. |
| Suggest names | `NAME_SUGGEST` | Only the service `suggestion` is asked for, with the top level domains of the host written with a leading dot; only names with the status `available` are returned, without a repeat. OpenSRS suggests only for a few top level domains (.com, .net, .org, .info, .biz, .us, .mobi); for another one the list is shorter or empty. No premium price is returned, because premium services are not asked for. An empty list of top level domains answers an empty list and sends nothing. |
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

- **The DNS management switch** (`IRegistrarDnsManagementPlugin`, `CREATE_DNS_ZONE` and `DELETE_DNS_ZONE`) is left out:
  the published reference does not say what a read of a domain without a zone answers, so the plugin cannot tell
  "already switched on" from a failure without guessing. It needs the behaviour of the test environment first.
- **Other zone commands** (`RESET_DNS_ZONE`, `FORCE_DNS_NAMESERVERS`) have no operation of the host to serve.
- **Not exposed by the host yet** (the SDK 3.19.0 has no operation for them): the transfer lists
  (`GET_TRANSFERS_AWAY`, `GET_TRANSFERS_IN`), sending the authorization code by e-mail (`SEND_AUTHCODE`), `REVOKE`, the
  price list per top level domain (`GET_PRICE`), hosted e-mail and the SSL trust service. They are separate OpenSRS
  products or have no operation in the contract.
- **In the SDK but not implemented:** child nameservers (glue records): the reference documents `create`, `modify` and
  `delete` of a nameserver, but no read of one and no response code for a host that exists or is gone, so a repeat could
  not be told from a failure and the idempotency promise of the SDK could not be kept. DNSSEC and restoring a domain from
  redemption: no command was found in the reference. The account balance (`GET_BALANCE`): the answer names no currency,
  and the SDK balance needs one, so the plugin would have to guess it.
- **Extended attributes.** OpenSRS takes registry data in a structure of its own per top level domain (`tld_data` and
  keys such as `legal_type` for .ca). The plugin does not send it, so a registration or a transfer whose context carries
  extended attributes is refused (`Other`) before anything is sent, instead of being registered without the data the
  registry asks for.
- **Registrant profile.** Each registration and transfer creates a new registrant profile with a random user name and
  password that are never stored, so the client cannot sign in to the OpenSRS storefront with it, and two domains of one
  client have two profiles. OpenSRS can link a new domain to the profile of an existing one (`reg_domain`), but the host
  does not say which other domain the client holds at OpenSRS, so the plugin cannot reuse a profile. This is a limit of
  the contract, not a choice of the plugin.
- **The price list** answers `NotSupported`: OpenSRS prices one domain at a time (`GET_PRICE`) and has no list per top
  level domain, and the pricing context of the host carries no list of top level domains to price.
- **E-mail forwarding** (`IRegistrarEmailForwardingPlugin`) and **WHOIS lookup** (`IRegistrarWhoisPlugin`) are not
  implemented: the OpenSRS domain API has no command for either, and the plugin does not fake one. The manifest lists
  only `registrarOperations`, which `PluginManifestTests` compares with the interfaces the class implements.

- **List of domains and suggestions** (new). *Checked:* `exp_from` and `exp_to` (`yyyy-MM-dd`) are required, `page` and
  `limit` are optional, and the answer holds `exp_domains` (`name`, `expiredate`), `page`, `total` and `remainder`.
  *Unclear:* the reference says page numbering starts at 0 and also that the default is 1 (the plugin starts at 1);
  it lists only the code 200; and it does not say how far back the range may reach. For suggestions the reference says
  `tlds` is an array and shows no example of its spelling (the plugin sends `.com`, with the dot), and that `maximum`
  sits inside `service_override`. *Verify* both on the test environment before going live.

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
  Domain/            pure rules of a registrar: domain names, dates, hosts, limits, the connection, enums
  Application/       OpenSrsRegistrarPlugin (the entry point), the operations it orchestrates, Interfaces/ (the port),
                     Protocol/ (the OpenSRS vocabulary: command and item names, the value tree, commands, the readers
                     of answers, the characters XML can carry)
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
against a fake that follows the same reference. Every item below was read again against that reference in November
2026 and is marked with the result. **Checked** means the reference says it. **Unclear** means the reference is silent
or contradicts itself. Nothing here was run against a live or test account (that needs credentials), so every item
marked **Unclear** or **Verify** must be confirmed on the OpenSRS test environment before going live.

- **Document type.** OpenSRS answers start with `<!DOCTYPE OPS_envelope SYSTEM 'ops.dtd'>`, and the reference shows
  three spellings of it. The parser prohibits every document type declaration; the plugin recognizes only these
  spellings, with no internal subset, and takes the declaration off the text first. A different declaration makes
  every call fail as malformed. *Verify:* a live answer was not available.
- **Where `domain` goes in a `get`.** The parameter table puts it in `attributes`, and some examples also put it at
  the top level. The plugin sends it in `attributes` only. *Unclear:* the reference still shows both and does not say
  which one is right.
- **Port.** The published reference gives port 55443 for both the live and the test API, and the plugin accepts that
  port only, in a saved address and in the address an exchange ended at. A proxy in front of OpenSRS on another port is
  refused as an address that is not an OpenSRS host. *Checked* earlier against the reference.
- **Response codes.** The plugin maps only the codes below, from the published list, where the meaning is clear for
  the kind of command: 440 insufficient funds; 420, 470 and 599 contact rejected; 485 domain taken (registration); 487
  and 552 transfer not allowed; 701 top level domain not serviced; 555 already renewed; 410 reseller not
  authenticated; 220 nothing to do. *Checked:* the list gives every one of these codes the meaning used here, except
  220, which the list does not contain; the page of the modify command documents it as "nothing to do, the auto renew
  mode is already the same". The code 465 is mapped in no scope: its meaning depends on the command (the list calls it
  invalid data, with nameserver and address examples), and the renewal page lists "domain already renewed" as 465 while
  the code list says 555 (only 555 is trusted), so an answer with 465 throws and the host retries. The code 480 is not
  mapped on a renewal, because a renewal runs only after the domain was found. A wrong authorization code on a transfer
  has no code in the published list, so there is no `EppCodeInvalid` refusal: such an answer throws. A wrong guess here
  turns a refusal into a thrown exception, never into a false success. *Unclear:* the code of a wrong authorization
  code and the codes of a refused zone write are not in the list.
- **A domain that is not the reseller's** answers `all_info` with `sponsoring_rsp` 0, or one of the codes 480 or 701.
  *Checked:* `sponsoring_rsp` is an item of `all_info`, and 480 is "not found or not owned". *Verify:* the answer for a
  domain of another reseller.
- **Times.** OpenSRS does not state the time zone of `expiredate`; it is read as UTC. The renewal check compares dates
  the plugin itself read, so a constant offset does not break it. *Checked:* the reference gives the format
  `YYYY-MM-DD HH24:MM:SS` and no time zone.
- **Contacts.** Phone numbers, countries and states are passed on as the host stores them; OpenSRS judges the formats
  (420 when the phone number is wrong). OpenSRS wants `+<country code>.<number>`. The host can send an administrative,
  a technical and a billing contact next to the registrant (`contact_set` keys `admin`, `tech` and `billing`); a role
  without one gets the registrant, except the technical role (see "Registrant profiles"). A contact change writes every
  role in the same `contact_set`, and a repeat is answered as already applied when every role already matches. A
  transfer sets `change_contact` so the contact is applied when it completes. *Checked:* `contact_set` with `owner`,
  `admin`, `billing` and `tech`, `custom_tech_contact` on a registration and `affect_domains` are as the reference
  describes them. *Verify:* the phone format, `change_contact` on a transfer, that a modify with `contact_info` takes an
  explicit `tech` entry, and that sending every role explicitly instead of `also_apply_to` is accepted for every top
  level domain (the reference says `also_apply_to` cannot name billing for .it).
- **Registrant profiles.** Each registration and transfer sends a random `reg_username` (16 letters and digits) and
  `reg_password` (20 letters and digits). Without a technical contact from the host it uses the reseller's own
  technical contact (`custom_tech_contact` 0); with one it sends it and sets `custom_tech_contact` 1.
  *Checked:* the reference takes 3 to 20 letters and digits for the user name, 10 to 20 characters for the password, and
  `custom_tech_contact` 0 for the reseller's contact. See "Registrant profile" above for why a profile is not reused.
- **Orders.** A pending order is recognized by the statuses `pending`, `waiting`, `pending_fax` and
  `ca_owner_approval` in `GET_ORDERS_BY_DOMAIN`, and counts only when its `type` is `new` (a registration) or
  `transfer`, and its `domain` is the domain asked about. A waiting order that lacks either item cannot be told from
  the one asked about, so the call throws. A registration answered with 250 or with `async_reason` is treated as
  pending. *Verify:* the status words of an order list were not on a page the reference links.
- **A pending registration.** The check on a pending order asks for the orders first, and asks `CHECK_TRANSFER` only
  when no order of the kind `new` or `transfer` waits. The plugin assumes `CHECK_TRANSFER` answers a success with a
  `status` for a domain that has no transfer. If OpenSRS answers an error code there, the poll of a domain that is
  neither held nor ordered throws until the domain arrives. *Verify.*
- **WHOIS privacy and the lock.** *Checked:* the privacy state is one of enabled, disabled, enabling and disabling, and
  a top level domain that does not allow privacy always answers disabled; the lock is changed with `lock_state` and
  only while `can_modify` is true in the status query.
- **Nameserver positions.** The plugin reads the position of a nameserver from `sort_order` in an answer and writes
  `sortorder` in a command. *Unclear:* the reference calls the answer item `sort_order` in its text and shows
  `sortorder` in its examples. A missing position keeps the order of the list, so the worst case is a list read in the
  order OpenSRS sent it.
- **DNS zone.** The plugin reads `records` as an associative array of lists by type (A, AAAA, CNAME, MX, SRV and TXT),
  with `subdomain`, `ip_address`, `ipv6_address`, `hostname`, `text`, `priority`, `weight` and `port`, and
  `nameservers_ok` as the flag that says the domain uses the OpenSRS DNS nameservers. *Checked:* these are the names on
  the get and set pages of the zone commands. *Unclear:* the reference does not say whether the zone itself is an empty
  `subdomain` (the plugin writes an empty one and reads an empty one or `@` as the zone itself); whether a zone with no
  record answers an empty `records` or none (the plugin takes an empty array or an empty associative array for an empty
  zone and throws on a missing item, so it can never rewrite a zone it did not read); whether other record types exist
  in a zone (the plugin throws on any other type, so it never deletes one); whether a write replaces the whole zone (the
  plugin assumes it, which is why it always writes the whole zone); and which response code a failed write has (the
  call throws). The reference documents no TTL for a record, so the plugin reports 0 and discards the TTL of the host.
  *Verify* all of this on the test environment before going live.
- **Settings.** The host builds `RegistrarConnection` from the saved settings by the `connectionRole` each setting
  declares in `plugin.json` (SDK 3.11.0): `username` is the `accountName`, `api_key` the `apiKey`, `api_url` the
  `apiUrl` and `test_mode` the `testMode`. The `ClientIp` member is not used: OpenSRS takes no address in the request.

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
