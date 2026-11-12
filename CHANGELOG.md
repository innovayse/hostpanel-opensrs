# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
