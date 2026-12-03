# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0]

### Added

- The list of the domains the reseller holds (`IRegistrarDomainListPlugin`, capability `registrarDomainList`), for
  importing them, read page by page through `GET_DOMAINS_BY_EXPIREDATE`. OpenSRS has no plain list, so the plugin asks
  for every expiry date a registration held now can have (from 400 days back to ten years ahead). The cursor is the page
  number; a cursor the plugin did not write is refused.
- Name suggestions (`IRegistrarSuggestionsPlugin`, capability `registrarSuggestions`) through `NAME_SUGGEST`. Only names
  OpenSRS offers as available are returned, at most the limit the host sets. Without a top level domain in the request
  the answer is empty and nothing is sent, because OpenSRS requires the list.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0 and `minHostVersion` is 0.12.0.
- A contact whose phone number the host parsed (`RegistrarContact.PhoneNumber`) is written to OpenSRS as `+CC.NNNN`, and
  the comparison of a contact change uses the same form, so a repeat is still answered as already applied.

## [1.3.0]

### Added

- Contacts per role. A registration, a transfer and a contact change now send the administrative, technical and billing
  contacts the host provides. A role without a contact of its own gets the registrant, except the technical role: without
  one the technical contact of the reseller stays, as before. A contact change writes every role and is answered as
  already applied only when every role already holds the wanted contact.
- The availability check now says why a name is not available: registered for a name that is taken, other for a premium
  or waiting name.

### Changed

- A registration or a transfer that carries extended attributes is refused (`Other`) before anything is sent, because
  the plugin does not send the registry data OpenSRS asks for per top level domain and would otherwise register without
  it.
- A contact change no longer uses `also_apply_to`: it sends the owner, administrative and billing contacts explicitly.
- `minHostVersion` is 0.8.0, because the plugin now reads members that SDK 3.11.0 added.

## [1.2.0]

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0, pinned to exactly that version. The settings in `plugin.json` now declare their `connectionRole`: `username` is the account name, `api_key` the API key, `api_url` the API address and `test_mode` the test mode, so the host builds the connection from the saved settings by role and not by the name of the setting. A test pins the roles. `minHostVersion` is unchanged: the roles only add information, so the plugin keeps loading on every host it loaded on before.

## [1.1.0]

### Added

- DNS records. The host can now read, add, update and delete the records of a domain's zone (A, AAAA, CNAME, MX, SRV and
  TXT) through `GET_DNS_ZONE` and `SET_DNS_ZONE`. OpenSRS keeps no TTL per record and replaces the whole zone on a
  write, so each change reads the zone, changes it in memory and writes it back whole, and a repeat is answered as
  already applied without a write. A zone that holds a record type the plugin does not represent, or a record that
  lacks a field, is not read, so a write can never delete what the plugin did not understand. A record that does not
  fit its type is refused as `DnsRecordInvalid` before anything is sent, a delegation record is not supported, and a
  domain that does not use the OpenSRS nameservers is refused because a change would show nothing.
- Tests for the directory, the domain gate and the API helper, which had none of their own, and for the zone and the
  DNS operations, including the repeat checks of the SDK.
- The README lists what needs a change of the SDK (the transfer lists, the e-mail of the authorization code, the list of
  domains by expiry date, glue records, name suggestions, revoke, the price list, contact roles, hosted e-mail and the
  SSL trust service), and why the registrant profile of an order is not reused.

### Changed

- The OpenSRS vocabulary (command and item names, the value tree, the commands, the readers of answers and the rule for
  characters XML can carry) moved from Domain to Application, under `Protocol`, so Domain keeps only the pure rules of a
  registrar. The layer test now also keeps XML out of Domain and pins where the vocabulary lives.
- Adopts `Hostpanel.Sdk` 3.10.0, pinned to `[3.10.0]`, and `minHostVersion` is 0.7.1, the first host release built on
  it. The plugin uses nothing that is new after 3.7.0.
- Every item under "Assumptions to verify in the test environment" in the README was read again against the published
  reference and is marked as checked, unclear or still to verify. The reference shows two spellings of the nameserver
  position (`sort_order` and `sortorder`) and still places `domain` of a `get` in two ways.
- A priority of 0 on an A, AAAA, CNAME or TXT record means "no priority" and is accepted, as a missing one is, instead of
  the record being refused as invalid.

## [1.0.1]

### Changed

- Adopts `Hostpanel.Sdk` 3.7.0, pinned to `[3.7.0]`.
- The secret mask of the connection is `SecretMask.Text` of the SDK, and the private constant is gone.
- The API client sends and reads through `PluginHttp`: the bounded read of the body and the check of the final address
  are the SDK's, and the hand-written copies are deleted. A refused or dropped connection, a TLS error and a deadline
  (30 seconds for the headers and for the body) arrive as a `PluginHttpException`, which is mapped to the plugin's own
  error in one place. The plugin now bounds each call itself instead of relying on the host's timeouts.
- The tests check with `PluginHttpContract` that the client of the transport does not follow a redirect, and the tests
  of the deleted bounded read are removed.

### Fixed

- An address counts as an OpenSRS host only on the port of its API (55443), in a saved address and in the address an
  exchange ended at, so a redirect to the same host on another port fails the call.
- The case sections of the order outcome and of the XML value reader that declare a variable are wrapped in braces.

### Added

- Client tests for an I/O error and for a timeout while the body of an answer is read: both end as a transport failure
  with no inner exception.
- The README says that the host's timeouts apply and the plugin reads no clock, and records the port as verified
  against the published reference.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- OpenSRS domain registrar plugin built against `Hostpanel.Sdk` 3.6.0, manifest version 2, capability
  `registrarOperations`.
- Availability check, registration, transfer in, renewal, the check on a pending order, transfer cancel, preparation
  of an outgoing transfer, authorization code, nameservers, auto renew, WHOIS privacy, registrar lock, contact read and
  change, and the connection test, over the OpenSRS XML API with the `X-Username` and `X-Signature` headers.
- Every repeat of a call ends in the same state: a registration or transfer that already exists or waits (an order
  OpenSRS forced into its pending queue is found in the list of orders and not ordered again), a renewal whose expiry
  already reached the host's expiry plus the years, and every switch already in the wanted state answer
  `AlreadyApplied`. The tests run the SDK's `RegistrarContract` checks.
- Fail closed: only a response code or structured item with a clear meaning becomes a refusal; every other answer
  throws, the code 465 included, because its meaning depends on the command. An order that OpenSRS puts in its pending
  queue is never reported as done.
- Input that no retry can mend is refused before anything is sent: a contact, a nameserver or an authorization code
  with a character XML cannot carry, a blank nameserver, and a reseller user name that cannot be a header value.
- A redirect to an address that is not an OpenSRS host fails the call, and the size limit of an answer holds with and
  without a declared length.
- Secrets: the key, the authorization code and the contact never appear in a result, an exception, a log line or a
  request address.
- Typed settings (reseller user name, API key, API address, test mode) in English, Russian and Armenian. The API
  address accepts only https addresses of the OpenSRS hosts, and a test mode account never reaches the live API.
- Marketplace listing: the OpenSRS icon, a cover and three screenshots at 1600 by 1000 with their editable sources in
  `design/`, tags, licence, host range, permissions and links. `PluginListingTests` and `ReleaseMetadataTests` pin
  them.
- DNS records and the price list answer `NotSupported`; the optional e-mail forwarding, DNS management and WHOIS
  interfaces are not implemented. The README says why.
