# Publishing and deployment

`dotnet publish` writes everything a deployment needs to one directory. This
page shows what to publish for each host, how to serve a browser deployment,
and how to keep it small.

## Publish

| Deployment | Command | Deploy |
| --- | --- | --- |
| A program, for Node.js | `dotnet publish -c Release -o publish/local` | The whole `publish/local` directory; run `node netwasm.host.mjs` |
| A program, for a WASI 0.3 host such as Wasmtime | The same | `publish/local/<AssemblyName>.wasm` alone |
| A component, such as an [HTTP service](http-services.md) | `dotnet publish -c Release -o publish` | `publish/<AssemblyName>.wasm` alone |
| A web page or worker | `dotnet publish -c Release -o publish` | The whole publish directory, as a static site |
| A program with `Main` in a web page | `dotnet publish -c Release -p:NetWasmPublishTarget=browser -o publish` | The whole publish directory |

A `JsModule` or `WitWebWorker` project publishes for the browser without the
extra property. Release builds optimize at `Oz` and minify the JavaScript host;
the host contains only the code its deployment uses.

## Node.js

The local deployment holds the program's `.wasm` file, the `netwasm.host.mjs`
launcher and the JavaScript the launcher needs. A program that uses
`HttpClient` carries the Node.js HTTP client under `node_modules`, so nothing is
installed on the target machine. Copy the directory anywhere with Node.js 24.15
or later and run it:

```bash
node publish/local/netwasm.host.mjs --dir ./data::/data first second
```

The launcher passes the arguments to `Main`, inherits the environment, grants
the network, clocks and random numbers, mounts only the directories named with
`--dir`, and exits with the program's exit code. See
[host capabilities](host-capabilities.md). A [split](code-splitting.md)
program's pieces, `<AssemblyName>.<piece>.lazy.wasm`, are part of the directory.

A `JsModule` for the `node` host publishes `<AssemblyName>.node.mjs`, which a
Node.js server or serverless function imports like any other module; see
[JavaScript interop](javascript-interop.md#choose-a-host).

## A browser deployment

The publish directory is a static site:

| File | What it is |
| --- | --- |
| `index.html` and your other content | Your page, from the project's content items |
| `browser/<AssemblyName>.mjs` and `.d.mts` | The module your page imports (`open()` or `run()`), and its TypeScript declarations |
| `browser/<AssemblyName>.wasm` | The program |
| `browser/<AssemblyName>.wasm.type-symbols`, `.wasm.method-symbols` | Type names (as `.wasm.type-names.json` for a program that opens no files and reads no names itself; none with `NetWasmTypeNames=None`) and stack-trace names, when the program uses them ([program sidecars](diagnostics.md#program-sidecars)) |
| `browser/<AssemblyName>.<piece>.lazy.wasm` | Each piece of a [split](code-splitting.md) program, fetched the first time its code runs |
| `browser/deployment.json` | A list of the deployment's files with their digests, for your own tools. Only the page of a component loads it |
| `browser/netwasm.page.mjs` | The JavaScript host of a module that a page opens with `open()`: written for the program, with only what it uses |
| `browser/netwasm.file-mounting.mjs` | What puts picked files into the program's file system, when the program uses files. The host loads it at the first `mount` |
| `browser/netwasm.*.mjs` of a component | NetWasm's JavaScript host for components, split into chunks |
| `browser/workers/<Name>/` | Each worker's own files |

Deploy the whole directory. Some files load only when a page needs them, such as
the lazy pieces, the code behind `mount`, and for a component the JavaScript
SHA-256 used on a page served over plain HTTP, so a directory missing one works
until that moment.

During development, `dotnet run` serves the published site on localhost; see
[run a browser project](sdk-quickstart.md#run-a-browser-project).

## Serve the published files

Copy the publish directory to any static host. It needs no server code and no
`Cross-Origin-Opener-Policy` or `Cross-Origin-Embedder-Policy` headers, and it
works over plain HTTP as well as HTTPS, for example a development build opened
from a phone on the local network. Startup checks each file it loads against its
SHA-256 digest, which the browser does as it downloads the file. Opening `index.html` from a `file://` URL does not work: browsers
block module scripts and `fetch` there.

The server must send `.mjs` files with a JavaScript MIME type such as
`text/javascript`, because browsers refuse to run a module script served as
anything else. Most static servers already do. Python's `http.server` on
Windows sends `text/plain` when the Windows registry lists `.mjs` as
`text/plain`, since registry entries override Python's own mapping. Set the
type when starting it from the publish directory (`py` on Windows):

```sh
python -c "import http.server, mimetypes; mimetypes.add_type('text/javascript', '.mjs'); http.server.test(http.server.SimpleHTTPRequestHandler, port=8000)"
```

or change the `Content Type` value under `HKEY_CLASSES_ROOT\.mjs` to
`text/javascript`.

Under a Content Security Policy, see [security](security.md).

## Caching

The files keep their names from one build to the next, except the host chunks of
a component, which are named after their content. Serve them so browsers revalidate (for
example `Cache-Control: no-cache` with an `ETag`), because startup checks each
file against the digests of the build the page module belongs to: a page that
loads a new `<AssemblyName>.mjs` and an old cached `.wasm` file stops with an
error that names the file instead of running mismatched code.

## Compression

WebAssembly and JavaScript compress well. The SDK writes no precompressed
files, so turn on Brotli or gzip in the server or CDN for `.wasm`, `.mjs`,
`.json` and the sidecar files. A small command-line program's component is
less than half its size after Brotli; see
[size measurements](size-and-methodology.md#collector-selection-and-compression).

## Keep it small

A Release build already leaves out what a program does not reach: unreachable
code, unused imports and every runtime feature it does not use. The remaining
choices trade size for speed or features:

| Choice | Effect |
| --- | --- |
| `NetWasmOptimization` | `Oz`, the Release default, is the smallest; `O3` is faster and larger. See [optimization](optimization.md). |
| `NetWasmGarbageCollector` | `Compact`, the default, is the smallest; `NetWasm` and `NetWasmGen` are faster and larger, and the better choice for server-side workloads. See [garbage collectors](runtime-garbage-collection.md). |
| `NetWasmTypeNames` | `ExceptionTypeNamesOnly` keeps only the exception types' names, for crash reports, and leaves out the code that loads names from a program that reads them; names then read `type#<id>`. `None` writes no type-symbols file at all, so the page requests none. |
| `NetWasmManagedStackTrace` | Off in Release: no stack-trace instrumentation and no method-symbols sidecar. |
| `UseSystemResourceKeys` | True by default: libraries report resource keys instead of carrying their full messages. |
| Time zone data | Only shipped when you add it; see [time zones](timezone-assets.md). |
| `NetWasmCodeSplitting` | Moves code only some features reach, such as a page or a dialog, into pieces fetched on first use, so the page starts with a smaller module. See [code splitting](code-splitting.md). |
| `NetWasmTlsSupport=false` | Leaves the `wasi:tls` import out of a program that can reach TLS but never uses it. |

### What adds to a download

An app that a page opens carries the parts of the runtime and of NetWasm's
JavaScript host that its reachable code needs. There is nothing to switch on or
off. When a download grows more than you expect, look for one of these:

| Your reachable C# code | Adds |
| --- | --- |
| Calls JavaScript with `[JSImport]`, or passes strings, objects or callbacks | The code that converts those values, and the one that binds modules |
| Awaits something that is not finished, or uses a timer | The event loop, in the program and in the page |
| Reads or writes files | The file system in memory, with the operations the program calls. The code behind `mount()` is a file of its own, loaded at the first call |
| Writes to the console | The console's encoding and buffering |
| Prints or reads the name of a type that is not known when it is built | The code that reads names, and a file with the names the program can read |
| Reads or writes JSON through a `JsonSerializerContext` | Converters and type information for each type in it and for the types of their properties, which can be most of an app with many types. See [many types in a JSON context](size-and-methodology.md#many-types-in-a-json-context) |
| Uses 64-bit memory or relaxed SIMD | The check that the browser has them |
| Creates objects that should be freed | The collector, and in the page the code that asks for a collection when the page is idle. A project with `NetWasmGarbageCollector` set to `Bump` has neither, and never frees memory |

Reachable includes the libraries you call: one call may bring files or
`async` with it.

[Size measurements](size-and-methodology.md) shows how small programs are and
how to reproduce the numbers, and how JSON and other features add to a
program's size.
