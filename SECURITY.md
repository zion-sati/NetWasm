# Security policy

NetWasm is pre-1.0 and has not had an independent security audit. A
security-sensitive deployment needs its own review of the exact NetWasm version,
host and granted capabilities it uses.

## Reporting a vulnerability

Report it privately through GitHub: on this repository's **Security** tab, choose
[**Report a vulnerability**](https://github.com/zion-sati/NetWasm/security/advisories/new).
Do not open a public issue, pull request or discussion for it.

Include what you can of the following:

- the NetWasm version, the target (`wasm32` or `wasm64`) and the optimization level
- the host and its version, such as Wasmtime, Node.js or a browser
- the smallest C# program or input that shows the problem
- what happens, and what desktop .NET does with the same program

NetWasm includes code from .NET and other open-source projects. If the problem
also occurs in desktop .NET, report it to Microsoft as
[.NET's security policy](https://github.com/dotnet/runtime/security/policy)
describes. If you are not sure whose problem it is, report it here. When it comes
from another project, we report it to that project privately and publish nothing
about it before that project does.

## What counts as a vulnerability

NetWasm aims to keep two promises:

- C# code that uses no unsafe code cannot corrupt memory, or read memory that the
  language does not give it access to.
- A program cannot use a capability that its host did not grant.

A case where NetWasm's compiler, runtime, CoreLib, libraries, generated host
adapters or build tools break one of these is a vulnerability. So is a flaw that
lets someone change what a NetWasm build or release contains.

These are not vulnerabilities in NetWasm:

- **A trap or an unhandled exception that ends the program.** Report it as an
  ordinary bug, unless untrusted input can use it to stop a service. In that case
  report it privately.
- **Unsafe code used outside its documented contract**, including the `Unsafe`
  class, pointers and `MemoryMarshal`'s reinterpreting methods. Its behavior is
  undefined, as [the documentation](docs/spec-deviations.md#unsafe-code-outside-its-documented-contract)
  explains.
- **An escape from the WebAssembly engine's sandbox.** Report it to the engine's
  project.
- **Building source code or packages you do not trust.** A NetWasm build runs
  MSBuild, which can run code from the project and its packages.

## Fixes

A security fix ships in a new release, and its release notes name it. Earlier
releases do not receive it, so upgrade to get it.

A published program contains the parts of CoreLib, the runtime and the native
libraries it uses. After upgrading NetWasm, rebuild and redeploy the program: a
program that was already built keeps the old code.

There is no response-time commitment and no bounty program.
