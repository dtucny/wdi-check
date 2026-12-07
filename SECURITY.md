# Security policy

## Supported versions

Only the [latest release](https://github.com/dtucny/wdi-check/releases/latest) gets fixes.
WdiCheck tells you when a newer one is out (Settings › WdiCheck updates).

## Reporting a vulnerability

Please report it privately, not in a public issue:
[report a vulnerability](https://github.com/dtucny/wdi-check/security/advisories/new). That form is
also under the repository's **Security and quality** tab: **Advisories**, then **Report a
vulnerability**. Say what you found, how to reproduce it and which version you used.

WdiCheck is maintained by one person in spare time, so there is no guaranteed response time. You
should hear back within about a week. A confirmed problem is fixed in a new release, and the
report is published as a security advisory, with credit to you unless you'd rather not be named.

## What counts

WdiCheck reads device and driver information from this PC, downloads JSON from WinDriverIndex,
asks GitHub for its latest release and asks Windows Update for driver offers. It never downloads
or installs drivers. Of most interest:

- data from WinDriverIndex, a mirror, or GitHub that makes WdiCheck crash, run code, write
  outside `%LOCALAPPDATA%\WdiCheck`, or open a link the listing didn't intend;
- anything that makes it send more about this PC than the [privacy section](README.md#privacy)
  says.

A wrong driver version or a mismatched device is a data problem, not a vulnerability: see
[CONTRIBUTING.md](CONTRIBUTING.md). Releases are not code-signed; that is known.
