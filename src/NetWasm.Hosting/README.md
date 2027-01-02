# NetWasm.Hosting

`NetWasm.Hosting` holds the JavaScript that runs NetWasm programs in browsers,
workers and Node.js, and the .NET client that runs a built program from desktop
tools. The package contains:

- the .NET descriptor, request, result, capability, and deployment contracts;
- the managed `INetWasmArtifactClient` for desktop tools and test adapters;
- the JavaScript modules under `tools/netwasm/hosting`, from which the SDK writes
  a program's host; and
- the versioned JSON schemas under `tools/netwasm/hosting/schemas`.

The package does not contain a managed guest runtime, test-framework protocol,
Node executable, native tool, or the JCO toolchain closure. Build-time
tool assets belong to `NetWasm.Toolchain`; the SDK supplies validated absolute
host-tool and package paths through the execution descriptor.

## The JavaScript host

The SDK writes a host for each program with a JavaScript host: it has only what
the program uses. A page imports `<AssemblyName>.mjs`, Node.js code
`<AssemblyName>.node.mjs`, a host of your own `<AssemblyName>.host.mjs`, and a
page with a worker the worker client. The modules in this package are parts of
those files, not an API: import what a publish writes. A component has the
hosting modules for components instead, bundled by the same build.

Explicit request environment values override inherited process values. The SDK
supplies clocks, randomness and the HTTP network policy. Filesystem preopens and
custom-host restrictions remain explicit.

## Running a built program from .NET

Desktop tools construct `NetWasmArtifactClient` and pass the target path that
MSBuild supplied together with explicit invocation arguments and distinct
writable stdout/stderr streams. The client replaces only the target path's
final extension with `.netwasm.execution.json` and `.netwasm.request.json`,
validates that both channels identify the same build, and launches only the
absolute host executable and launcher recorded by that descriptor. It performs
no Node, package, SDK or test-framework discovery. The returned
`NetWasmExecutionResult` remains distinct from application stdout and stderr.

At this low-level boundary, `request.arguments` is the complete WASI command
line, including the program name at index zero. SDK-generated requests supply
the logical assembly name automatically. Direct request authors supply that
entry themselves; additional invocation arguments are appended after it.

The launcher is the one the build wrote for the program, which the descriptor
names. It takes three distinct absolute, canonical channels:

```sh
node <launcher> \
  --descriptor /absolute/app.netwasm.execution.json \
  --request /absolute/request.json \
  --result /absolute/result.json
```

Use `--request -` to read the request JSON from stdin. Application stdout and
stderr remain the process streams; the launcher writes exactly one LF-terminated
structured result to a new result file and never overwrites an existing file.
A process exit code of zero means that structured transport completed: the guest
exit code or host failure is carried by the result. Exit code one is reserved
for failure before the result channel can complete.

The SDK adds `--replace-result` for its bounded `$(TargetDir)` result channel so
repeated `dotnet run --no-build` invocations replace only that prior result.
Direct launcher callers omit the flag and retain create-new-only behavior.
