# Security

This page covers what a NetWasm program can reach, how a browser deployment
checks what it loads, and the Content Security Policy a page needs.

NetWasm is pre-1.0 and has had no independent security audit. A
security-sensitive deployment needs its own review of the exact NetWasm
version, host and capabilities it uses. The [security policy](../SECURITY.md)
says what counts as a vulnerability, how to report one privately and how fixes
ship. Do not report one in a public issue.

## What a program can reach

A program reaches only what its host grants: the directories mounted into its
sandbox, and the network, clocks and other WASI capabilities the host
supplies. It cannot open other files, start processes or read machine and user
information; see [host capabilities](host-capabilities.md). A program imports
only the capabilities its reachable code uses, so a component's imports list
everything it can ask its host for.

In a browser, a program reaches the page only through the JavaScript modules it
declares with `[JSImport]` and `NetWasmJavaScriptModule` items, and through
NetWasm's own host. There is no implicit DOM, storage or global module
registry. Its `HttpClient` requests go through `fetch`, under the browser's
usual same-origin and CORS rules.

## Learning about security fixes

NetWasm publishes a security fix with a GitHub advisory that names the affected
packages. `dotnet restore` checks a project's packages against the advisories
NuGet.org carries and warns with `NU1901` to `NU1904`, by severity, when one
applies. To make a build fail instead, list those codes in `WarningsAsErrors`.

A program contains the parts of CoreLib, the runtime and the native libraries
it uses, OpenSSL and Brotli among them. Updating the packages changes nothing
in a program that is already deployed: rebuild it and deploy it again.

## Checking a downloaded package

From 0.19.0 on, each [GitHub Release](https://github.com/zion-sati/NetWasm/releases)
carries two files. `netwasm-<version>.spdx.json` is a bill of materials in SPDX
format: the third-party parts inside each package, with their versions.
`netwasm-<version>.contents.json` lists the SHA-256 digest of every file in every
package. Both are signed by the workflow that built the release, which the
[GitHub CLI](https://cli.github.com) checks:

```bash
gh attestation verify netwasm-0.19.0.contents.json --repo zion-sati/NetWasm
```

NuGet.org adds its own signature to a package, so the digest of a whole `.nupkg`
differs from the one that was built. Compare its files instead, with the script
in the NetWasm repository:

```bash
python3 eng/package-contents.py check --contents netwasm-0.19.0.contents.json netwasm.sdk.0.19.0.nupkg
```

## What startup checks

The page module carries the SHA-256 digest of the program and of every data file it
loads. Startup checks each against its digest before using it, so a modified or
mismatched file stops startup instead of running. NetWasm's own JavaScript files are
modules the browser imports, like the page module itself, so nothing checks those:
their digests are in `deployment.json` for your own tools. The browser does this as it
downloads a file, through the `integrity` option of `fetch`, also on a page
served over plain HTTP.

The page of a component reads the digests from the deployment's manifest,
`deployment.json`, whose own digest the page module carries. It hashes the files
itself: with `crypto.subtle` in a secure context (HTTPS, or `localhost`), and in
JavaScript, with the same result, on a page served over plain HTTP. It also imports the
component's JavaScript modules from the bytes that were checked: startup fetches
each module, checks it, and imports it from a `blob:` URL that holds those bytes.

## Content Security Policy

A page with a Content Security Policy must allow module scripts from the site
and WebAssembly compilation:

```text
Content-Security-Policy: default-src 'self'; script-src 'self' 'wasm-unsafe-eval'
```

With this policy a page starts in Chrome, Firefox and Safari; without
`'wasm-unsafe-eval'` it stops at startup with a policy violation in each. The page
of a component also imports the checked modules above, so it needs `blob:` in
`script-src` too. So does a page that compiles programs with
`NetWasm.Compiler.Browser` and imports the host it writes from a `blob:` URL.

The runtime uses no `eval`, `new Function` or `innerHTML`. If the policy also
restricts `connect-src` (or `default-src`), allow the site itself, from which
startup fetches the program's files, and every origin the program's
`HttpClient` calls.

## Cross-origin isolation

A deployment needs no `Cross-Origin-Opener-Policy` or
`Cross-Origin-Embedder-Policy` headers: NetWasm uses no `SharedArrayBuffer` and
no threads.
