# JavaScript interop

NetWasm provides a closed-world JavaScript boundary through
`System.Runtime.InteropServices.JavaScript`. Use `[JSImport]` for managed-to-
JavaScript calls and `[JSExport]` for JavaScript-to-managed calls. The compiler
generates the reachable adapters and an exact interop manifest; there is no
reflection-based discovery or global module lookup.

The quickest complete example is the JavaScript module template:

```sh
dotnet new install NetWasm.Templates
dotnet new netwasm-app -n Greeter --host page
cd Greeter
dotnet publish -c Release
```

Serve `bin/Release/net10.0-netwasm/publish` over HTTP and open `index.html`. The
template contains a managed export, a managed import, its JavaScript module that
writes to the page, and a page script that opens the module, calls the export,
and closes it. Use `--host worker` to run the same kind of module in a Web Worker
behind a generated Promise-based client; see [C# Web Workers](web-workers.md)
for the worker contract. [DOM and Canvas from C#](dom-and-canvas.md) builds a
complete page: DOM reads and writes, event handlers and a Canvas animation.

## Call C# from a page

A `JsModule` project publishes C# exports as a JavaScript module instead of a
program with `Main`:

```xml
<PropertyGroup>
  <OutputType>JsModule</OutputType>
  <NetWasmJavaScriptHosts>page</NetWasmJavaScriptHosts>
</PropertyGroup>
```

Publish writes `browser/<AssemblyName>.mjs` and its `.d.mts` declarations,
which type every export and name its parameters after the C# parameters. A
string, array or `JSObject` is typed with `| null` unless C# declares it
non-nullable under `<Nullable>enable</Nullable>`. A page opens the module, calls
its exports and closes it:

```js
import { open } from "./browser/Calculator.mjs";

const app = await open({ stdout: line => console.log(line) });
app.Add(2, 3);                  // 5, synchronously on the page
await app.FetchTitle(url);      // a Task<string> export returns a Promise
app.failure.then(error => console.error(error));
await app.close();
```

`open()` returns a frozen object with one method per export, plus `close()` and
`failure`. Each call to `open()` starts an independent instance. `failure`
settles when the instance traps, runs out of call stack or fails, or after
`close()`; calls after any of these throw `NetWasmHostError`. A C# exception
that leaves an export is not a failure of the instance: the call throws
`NetWasmManagedError`, and the instance stays usable. `Environment.Exit` and
`Environment.FailFast` end the instance as a trap does: the call that led to
them, calls after it and `failure` give a `NetWasmHostError` whose `exitCode` is
the program's exit code, 134 for `FailFast`. In a worker, the error's `exitCode`
is the same. `close()` releases every handle the instance holds.

An exception that leaves a finalizer is one that nothing in the program can
catch, and it ends the instance too, as it ends the process on desktop .NET. The
call in which the finalizer ran throws a `NetWasmManagedError` with the
exception's message, also when that call is an export that had only to return.
`failure` and later calls give a `NetWasmHostError` whose `cause` is that error.
Catch exceptions inside the finalizer to keep the instance.

Every option is optional:

| Option | Effect |
| --- | --- |
| `stdout`, `stderr` | Receive guest output one line at a time, asynchronously: a line an export writes arrives after the export returns. `stderr` also receives a report of each managed exception that leaves an export. Default: the console. |
| `environment` | Adds or replaces environment variables over the project's `NetWasmEnvironmentVariable` items. |
| `modules` | Supplies import modules at runtime, keyed by module name, beside the bundled `NetWasmJavaScriptModule` items (the program's, its project references' and its packages'). The project declares each module passed here with `HostSupplied="true"`. A module may not be both. |
| `onNotification` | Receives notifications an import module sends, after the import returns. |

A synchronous export runs on the page's thread and blocks it until it returns.
Return `Task` or `ValueTask` from an export for long work, or host the module
in a worker.

### Choose a host

`NetWasmJavaScriptHosts` selects where the module runs:

| Host | Calls | Use it when |
| --- | --- | --- |
| `page` (default) | Synchronous exports return values; `Task` exports return Promises. Import modules may use the DOM. | C# drives page UI, or calls are short. |
| `worker` | Every export returns a Promise. Import modules run in the worker and reach the page through notifications. | Work is long enough to block the page. |
| `page;worker` | Publishes both, each with its own small host. | The page needs some calls of each kind. |
| `node` | As `page`, from Node.js code. Bundled modules, a project reference's or package's included, are bound as on the page; host-supplied modules are passed to `open()`. | A server, CLI or serverless function calls C#. |
| `custom` | As `page`. Your code compiles the module and reads its files; see [Load the module yourself](#load-the-module-yourself). | The app's files come from somewhere other than a URL or a folder, such as a cache, an archive or your own server. |

The worker host publishes `browser/<AssemblyName>.worker-client.mjs`; see
[C# Web Workers](web-workers.md). The node host publishes
`<AssemblyName>.node.mjs`, at the root of the publish directory when it is the
only host and under `browser/` beside a page or worker:

```js
import { open } from "./publish/Functions.node.mjs";

const app = await open({ modules: { probe: { report: console.log } } });
console.log(await app.FetchTitle("https://example.com/"));
await app.close();
```

The project declares `probe` as a module its host supplies:
`<NetWasmJavaScriptModule Include="probe" HostSupplied="true" />`.

A Node.js host loads the deployment from its files and makes HTTP requests
with Node.js's `fetch`, so a serverless handler imports the module like any
other dependency. A `JSObject` stays in the realm that created
it, so the worker host rejects exports that pass one (NWSDK081).

### Load the module yourself

With `NetWasmJavaScriptHosts` set to `custom`, the build publishes
`<AssemblyName>.host.mjs`, one file that fetches nothing. Your code gives it
the compiled module, and the files the app reads when it starts:

```js
import { readFile } from "node:fs/promises";
import { createHost, files } from "./publish/Functions.host.mjs";

const read = name => readFile(new URL(`./publish/${name}`, import.meta.url));

const module = await WebAssembly.compile(await read("Functions.wasm"));
const app = await createHost(module, { readFile: file => read(file.name) });
console.log(app.Add(1, 2));
await app.close();
```

`createHost()` takes the options of `open()`, `readFile` and `loadPiece`, and
returns what `open()` returns. `files` lists every file the app may ask for, so you can
fetch them ahead. Each has a `name`, a `kind`, a `size` in bytes, and the
`sha256` of its bytes:

| Kind | What it is | Without it |
| --- | --- | --- |
| `type-names`, `stack-trace-names` | Names for `Type.Name` and stack traces | The app runs without those names |
| `time-zones` | Time zone data | `createHost()` fails |
| `lazy-piece` | A part of an app that uses [code splitting](code-splitting.md) | The C# call that needs it fails |

- `createHost()` calls `readFile` once for each file that is not a `lazy-piece`,
  before the app starts. It returns a `Uint8Array` or an `ArrayBuffer`, or a promise of one. Return
  `undefined` for a file you leave out.
- The published `<AssemblyName>.host.d.mts` declares `readFile` only for an app
  that has such files, and requires it only for time zone data.
- `createHost()` checks no digests. Check `sha256` yourself if the files come
  from a place you do not trust.
- An app that uses code splitting needs `loadPiece`:
  `createHost(module, { loadPiece: async piece => WebAssembly.compile(await read(piece.name)) })`.
  It returns the compiled module, or a promise of one. The app calls it when C#
  first needs the piece, not at the start, and again only if it failed. Its error
  reaches C# as a `JSException`. A piece from another build is refused.
- The module must come from the same build as the host. One with other imports or
  exports, or built with another version of NetWasm, is refused.

An app that uses `System.IO` files gets an in-memory file system here too, and
the host module exports `mount`, `unmount` and `sync`; see
[Read and write files the user picked](#read-and-write-files-the-user-picked).
Every app that one host module starts shares that file system.

`HttpClient` sends its requests through the page's or Node.js's own `fetch`.

An app that uses the clocks, random numbers or HTTP without the project
granting them has no host at all: the build stops with NWSDK133 and names what
to grant.

### Serve what C# asks the system for yourself

C# reads the time, random numbers, files and standard input, writes its output and sends HTTP requests through
[WASI](https://github.com/WebAssembly/WASI) interfaces. A module named after an
interface serves it in place of NetWasm's own code, which is then not in the
bundle:

```xml
<ItemGroup>
  <NetWasmJavaScriptModule Include="clock.mjs" Module="wasi:clocks/system-clock" />
</ItemGroup>
```

```js
// clock.mjs
export const now = () => ({ seconds: 1_700_000_000n, nanoseconds: 0 });
export const getResolution = () => 1_000_000n;
```

`DateTime.UtcNow` now returns that time. To choose the module when the app
starts instead, declare it with
`<NetWasmJavaScriptModule Include="wasi:clocks/system-clock" HostSupplied="true" />`
and pass it: `open({ modules: { "wasi:clocks/system-clock": { now, getResolution } } })`.

| Interface | Functions |
| --- | --- |
| `wasi:clocks/system-clock` | `now()` returns `{ seconds, nanoseconds }`, a `bigint` and a number. `getResolution()` returns nanoseconds as a `bigint`. |
| `wasi:clocks/monotonic-clock` | `now()` and `getResolution()` return nanoseconds as a `bigint`. `waitFor(nanoseconds)` takes a `bigint` and returns a promise that resolves after that time, for `Task.Delay` and other timers. |
| `wasi:random/random` | `getRandomBytes(count)` takes a `bigint` and returns a `Uint8Array` of 1 to `count` bytes. `getRandomU64()` returns a `bigint`. |
| `wasi:random/insecure` | `getInsecureRandomBytes(count)` and `getInsecureRandomU64()`, as above. |
| `wasi:random/insecure-seed` | `getInsecureSeed()` returns an array of two `bigint`s. |
| `wasi:cli/environment` | `getEnvironment()` returns an array of `[name, value]`, `getArguments()` an array of strings, and `getInitialCwd()` a string or `undefined`. |
| `wasi:cli/stdout`, `wasi:cli/stderr` | `writeViaStream(data)` gets everything C# writes, as an async iterable of `Uint8Array`, and returns `{ tag: "ok" }`, or a promise of it, once it has read that. |
| `wasi:cli/stdin` | `readViaStream()` returns `[data, { tag: "ok" }]`. `data` is an iterable of `Uint8Array`, arrays of bytes, or single bytes. |
| `wasi:filesystem/preopens` | `getDirectories()` returns an array of `[directory, path]`: all files of the program. See [Serve files](#serve-files). |
| `wasi:http/client` | `send(request, { Fields, Request, Response })` returns a `Response`, or a promise of one. See [Send HTTP requests yourself](#send-http-requests-yourself). |

These are the shapes the Component Model's JavaScript bindings use, so a
function written for them works here. An npm package that has an interface's
functions needs one module that exports them under WASI's names:

```js
// clock.mjs, for Module="wasi:clocks/system-clock"
import { systemClock } from "@bytecodealliance/preview3-shim/clocks";
export const { now, getResolution } = systemClock;
```

That package's clocks, random numbers, output and HTTP client work in a NetWasm
app. Its client needs its `types` too, as `wasi:http/types`. Its files do not
work there; [serve your own](#serve-files) instead.

TypeScript can check your module against them. The build writes the types to
`obj/netwasm-wasi.d.ts`; add that file to `include` in your `tsconfig.json`, and
import them from `netwasm:wasi`:

```ts
import type { SystemClock } from "netwasm:wasi";
export const now: SystemClock["now"] = () => ({ seconds: 0n, nanoseconds: 0 });
```

In a JavaScript file, with `checkJs`, write
`/** @type {import("netwasm:wasi").SystemClock["now"]} */` above the function.

```js
// stdout.mjs, for Module="wasi:cli/stdout"
export async function writeViaStream(data) {
  const decoder = new TextDecoder();
  for await (const chunk of data) {
    document.querySelector("#output").append(decoder.decode(chunk, { stream: true }));
  }
  return { tag: "ok" };
}
```

- C# never waits for your output: the bytes arrive after it wrote them, in
  order. Return `{ tag: "err", val: "pipe" }`, or stop reading, and C# writes
  into nothing from then on. The options `stdout` and `stderr` of `open()` have no
  effect on output you serve. An app that serves neither stream hands NetWasm's host
  its output with one call, which takes less code. `nwc -hosttakesoutput+` does so
  for a module that a host NetWasm wrote runs; a host of your own may lack the call.
- C# cannot wait in a JavaScript host, so `data` for `wasi:cli/stdin` must have its
  bytes at hand. Reading from a `ReadableStream` or another async iterable
  throws `PlatformNotSupportedException` in C#.
- An interface is yours as a whole. If the program calls a function your module
  lacks, the build stops and names it; for a `HostSupplied` module, `open()`
  fails and names it.
- Return the value, not a promise: C# waits for it. Only `waitFor`, `send` and
  [some methods of files](#serve-files) may return a promise. If C# cancels the
  wait, the promise is ignored.
- If a function throws, or returns a value of another type, the instance ends:
  C# stopped in the middle of its work. The call into C# fails with a
  `NetWasmHostError` whose `cause` is your error, and `failure` settles with it.
- Do not call an export from such a function. The call is refused with a
  `NetWasmHostError`.
- A clock or random numbers the project denies, with `NetWasmClockGrant` or
  `NetWasmRandomness`, cannot be served.
- The name needs no version. With one, such as `wasi:clocks/system-clock@0.3`, the
  build stops once NetWasm moves to another version of WASI.

#### Serve files

To give C# files that JavaScript has, [mount](#read-and-write-files-the-user-picked) them. Serve
`wasi:filesystem/preopens` when you have a store of your own, such as a
database, and C# is to write to it as well. `File`, `Directory`, `FileStream`
and the rest then work on your objects:

```js
// store.mjs, for Module="wasi:filesystem/preopens"
const contents = new Map([["notes.txt", new Uint8Array(0)]]);
const fail = tag => { throw Object.assign(new Error(tag), { payload: { tag } }); };

class File {
  constructor(name) { this.name = name; }
  stat() {
    return { type: { tag: "regular-file" }, linkCount: 1n, size: BigInt(contents.get(this.name).length) };
  }
  readViaStream(offset) {
    return [[contents.get(this.name).subarray(Number(offset))], { tag: "ok" }];
  }
  writeViaStream(data, offset) {
    const before = contents.get(this.name).subarray(0, Number(offset));
    contents.set(this.name, Uint8Array.from([before, ...data].flatMap(chunk => [...chunk])));
    return { tag: "ok" };
  }
}

const root = {
  openAt(pathFlags, path, openFlags, flags) {
    if (openFlags.create && !contents.has(path)) contents.set(path, new Uint8Array(0));
    if (!contents.has(path)) fail("no-entry");
    if (openFlags.truncate) contents.set(path, new Uint8Array(0));
    return new File(path);
  },
  statAt: (pathFlags, path) => contents.has(path) ? new File(path).stat() : fail("no-entry"),
};

export const getDirectories = () => [[root, "/"]];
```

A directory and an open file are objects with the methods of `Descriptor` in
`netwasm:wasi`, `FilesystemTypes.Descriptor` in TypeScript. You need only the
methods your C# reaches: `readDirectory` for `Directory.GetFiles`, `unlinkFileAt`
for `File.Delete`, and so on.

- A method that fails throws an error with a `payload`: `{ tag: "no-entry" }`
  becomes a `FileNotFoundException`, `{ tag: "access" }` an
  `UnauthorizedAccessException`. An error without one, such as that of a method
  you left out, is a mistake and ends the instance.
- `openAt`, `stat` and `statAt` may return a promise, for C# that uses `File`'s
  async methods. See [Files that come later](#files-that-come-later).
- Every other method answers at once, with contents in an array or another
  iterable. A promise or a `ReadableStream` throws `PlatformNotSupportedException`
  in C#.
- `writeViaStream` is called when C# has written everything, and gets it all:
  use `for` or `for await`. It may keep the bytes.
- C# lets go of a file by calling `[Symbol.dispose]()`, if it has that method.
  The session does so for those still open when it closes.
- `mount()` is not there for such an app. Its own files, such as the names of
  its types, stay with the host.

##### Files that come later

A store that has to look for a file first, such as a database, returns a promise
from `openAt`. `File`'s async methods wait for it, and other C# runs meanwhile:

```csharp
string notes = await File.ReadAllTextAsync("/notes.txt", cancellationToken);
```

- These methods wait: `ReadAllTextAsync`, `ReadAllBytesAsync`,
  `ReadAllLinesAsync`, `ReadLinesAsync`, and those that write or append.
- Everything else needs the file at once, as it does in .NET: `new FileStream`,
  `File.OpenRead`, `File.Exists`, `Directory`. If the answer is a promise, they
  throw `PlatformNotSupportedException`. So does an `async` method of C# that
  calls them.
- For a library that opens a path itself, load the bytes first:

  ```csharp
  byte[] font = await File.ReadAllBytesAsync("/fonts/text.ttf");
  using var stream = new MemoryStream(font); // for the library
  ```

- `ReadAllBytesAsync` and `ReadLinesAsync` throw from the call when a file cannot
  be opened, as in .NET. For a file that comes later, the task fails instead, or
  the first line.
- If C# cancels, it gets its `OperationCanceledException` at once. A descriptor that
  your promise still brings is disposed.
- This is for an app that JavaScript runs. In a WASI component each of these
  methods blocks until its file is open, as in .NET.
- An app that serves no `wasi:filesystem` interface uses the files of NetWasm's
  host, which answer at once, so the build leaves out the code that waits. A
  module that you compile with `nwc` itself has that code: 5 to 12 KB in a small
  program that reads files this way. `nwc -hostfilesatonce+` leaves it out, for a
  host that always answers at once.
- If a host answers later for a file although the app was built without that
  code, the call throws `PlatformNotSupportedException`, which names the
  `NetWasmJavaScriptModule` item to add.

##### Files of the private file system

This module opens a file of the browser's private file system when C# asks for it,
in an app that runs in a worker. C# then uses the file where it is:

```js
// store.mjs, for Module="wasi:filesystem/preopens" and Module="store"
const files = new Map();
const fail = tag => { throw Object.assign(new Error(tag), { payload: { tag } }); };

export async function prepare(name) {
  if (files.has(name)) return;
  const folder = await navigator.storage.getDirectory();
  const handle = await folder.getFileHandle(name, { create: true });
  files.set(name, await handle.createSyncAccessHandle());
}

class OpenFile {
  constructor(file) { this.file = file; }
  stat() { return { type: { tag: "regular-file" }, linkCount: 1n, size: BigInt(this.file.getSize()) }; }
  readViaStream(offset) { return [this.read(Number(offset)), { tag: "ok" }]; }
  *read(at) {
    const buffer = new Uint8Array(65536);
    for (let count; (count = this.file.read(buffer, { at })) > 0; at += count) yield buffer.slice(0, count);
  }
  writeViaStream(data, offset) {
    let at = Number(offset);
    for (const chunk of data) at += this.file.write(chunk, { at });
    return { tag: "ok" };
  }
  setSize(size) { this.file.truncate(Number(size)); }
  sync() { this.file.flush(); }
}

const folder = { type: { tag: "directory" }, linkCount: 1n, size: 0n };
const find = name => new OpenFile(files.get(name) ?? fail("no-entry"));
const root = {
  openAt(pathFlags, name, openFlags) {
    const file = find(name);
    if (openFlags.truncate) file.setSize(0);
    return file;
  },
  stat: () => folder,
  statAt: (pathFlags, name) => name === "." ? folder : find(name).stat(),
};
export const getDirectories = () => [[root, "/"]];
```

```csharp
[JSImport("prepare", "store")]
private static extern Task Prepare(string name);

await Prepare("video.bin");
using var file = new FileStream(
    "/video.bin", FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 65536);
```

Such an app serves all its files, so it has no `mount()`. When JavaScript knows the
file, [`mount` it in place](#use-a-large-file-where-it-is) instead.

#### Send HTTP requests yourself

Serve `wasi:http/client` to change every request `HttpClient` sends, such as to
add a token, or to answer some from a cache:

```js
// client.mjs, for Module="wasi:http/client"
import { getToken } from "./session.mjs";

const text = bytes => new TextDecoder().decode(bytes);
const bytes = text => new TextEncoder().encode(text);
const fail = (tag, cause) => { throw Object.assign(cause, { payload: { tag, val: cause.message } }); };

export async function send(request, { Fields, Request, Response }) {
  const { tag, val } = request.getMethod();
  const headers = request.getHeaders().copyAll().map(([name, value]) => [name, text(value)]);
  const chunks = [];
  for await (const chunk of Request.consumeBody(request, { tag: "ok" })[0]) chunks.push(chunk);

  const url = `${request.getScheme().tag}://${request.getAuthority()}${request.getPathWithQuery()}`;
  const answer = await fetch(url, {
    method: val ?? tag.toUpperCase(),
    headers: [...headers, ["authorization", `Bearer ${await getToken()}`]],
    body: chunks.length === 0 ? undefined : new Blob(chunks),
  }).catch(cause => fail("internal-error", cause));
  const body = await answer.arrayBuffer().catch(cause => fail("internal-error", cause));

  const [response] = Response.new(
    Fields.fromList([...answer.headers].map(([name, value]) => [name, bytes(value)])), [body], { tag: "ok" });
  response.setStatusCode(answer.status);
  return response;
}
```

The request and the three classes are those of `wasi:http/types`,
`HttpTypes` in `netwasm:wasi`.

- A request that fails throws an error with a `payload`, one of
  `HttpTypes.ErrorCode`, such as `{ tag: "connection-refused" }`. C# gets an
  `HttpRequestException`. An error without one is a mistake and ends the instance.
- The value of a header is a `Uint8Array`.
- The body of a response is an iterable, an async iterable or a `ReadableStream`
  of bytes. C# reads it as it arrives.
- The third argument of `Response.new` tells how the body ended. If the body can break off,
  give a promise, and settle it with
  `{ tag: "err", val: { tag: "HTTP-response-incomplete" } }` when it does. The body itself
  must not throw.
- If C# cancels the request, your function is not told, and its response is
  dropped. If C# stops reading the response, the body gets `return()`.
- `send` may call an export of the app.
- An implementation with classes of its own serves `wasi:http/types` as well,
  and gets requests of its own `Request` class.
- The project has to grant the network, as for the host's own requests.

Only an app with `NetWasmJavaScriptHosts` can do this: the build stops with
NWSDK124 anywhere else. In a `worker` your functions run in the worker. A page cannot
hand them to its worker, so there the item has to name a file, and the build
stops with NWSDK131 for a `HostSupplied` one. If the app names an
interface it cannot serve, the build stops with NWSDK133, which lists those it can.

## Declare imports and exports

Every reached import must be a bodyless static method that names its module,
or, as on .NET's browser runtime, a global function:

```csharp
using System.Runtime.InteropServices.JavaScript;

public static partial class WorkerExports
{
    [JSImport("report", "example.notifications")]
    private static extern void Report(int completed, int total);

    [JSExport("run")]
    public static int Run(int total)
    {
        Report(total, total);
        return total;
    }
}
```

As on .NET, a dotted name is a path through the module: `[JSImport("Format.wrap",
"example.text")]` calls `wrap` on the module's `Format` export, with `Format` as
`this`. An import without a module names a function on `globalThis`, such as
`[JSImport("globalThis.clearTimeout")]`; any other import without a module stops
the build.

Several methods can import the same function, also from different assemblies,
each with its own parameter and result types:

```csharp
[JSImport("globalThis.console.log")]
private static extern void Log(int value);

[JSImport("globalThis.console.log")]
private static extern void Log(string value);
```

An import may also be declared `static partial`, as on .NET's browser runtime,
so such declarations compile unchanged; the SDK supplies the implementing
declaration. A partial import needs an accessibility modifier, such as
`internal`, or the build fails with NWJS001:

```csharp
[JSImport("report", "example.notifications")]
internal static partial void Report(int completed, int total);
```

Every export must be a static method with a managed body. Export names must be
unique; omitting the name uses the method name. NetWasm does not discover
instance methods, assemblies, or attributes at runtime.

An export can be declared in any assembly the application references, so a
library can ship the callbacks its JavaScript host calls. All exports share the
module's namespace. A name declared twice, in the application or in any library,
fails the build with an error that names both declarations and their assemblies,
so give a library's exports distinctive names, for example with a library
prefix.

Supply each application-owned module explicitly:

```xml
<ItemGroup>
  <NetWasmJavaScriptModule Include="notifications.mjs"
                           Module="example.notifications" />
</ItemGroup>
```

```js
export function createWorkerImports(notify) {
  return Object.freeze({
    report(completed, total) {
      notify("progress", [completed, total]);
    },
  });
}
```

A page or worker includes only the declared modules its reachable imports use.
A module for an optional feature costs nothing in a build that leaves the
feature out.

The build bundles each module with the files it imports. A module whose file
does not exist stops the build with `NWSDK093`, which names the module and the
path, and a missing file that a module imports stops the bundle with the path
it could not resolve. A file written by an earlier build step, such as a
JavaScript bundler, must exist by then.

Every module a reachable `[JSImport]` names must be supplied. After the
program compiles, the build stops with `NWSDK108` for each module nothing
supplies, naming the module and the assemblies whose imports need it. A module
is supplied by a `NetWasmJavaScriptModule` item of the program, of a project it
references, directly or through other projects, or of a package it references,
directly or through other packages. A module the page or Node.js code passes to
`open()` instead is declared by the program, so the build knows it is coming:

```xml
<ItemGroup>
  <NetWasmJavaScriptModule Include="analytics" HostSupplied="true" />
</ItemGroup>
```

A library whose imports call its own module declares it with an ordinary item,
and the module reaches every program that references the library, through a
project reference or a package, with nothing else to write:

```xml
<!-- Contoso.Charts.csproj -->
<ItemGroup>
  <NetWasmJavaScriptModule Include="charts.mjs" Module="contoso.charts" />
</ItemGroup>
```

Packing the library adds the module and a generated
`buildTransitive/<PackageId>.targets` that declares it, so packages that depend
on it carry it on to their consumers. Only a program decides what its host
supplies: a library's `HostSupplied` item stops the build with `NWSDK110`. Two
sources for one module name with different contents stop the build with
`NWSDK109`, which names both owners and files; identical copies are one module.
The page, worker and node hosts bind a bundled module with nothing passed to
`open()`, and `open()` rejects a module passed as well. If the modules passed
to `open()` and those bundled still differ from what the program imports,
`open()` names each missing and unexpected module.

A program whose reachable code uses no JavaScript module has no code in its host
to bind one. `open()` still checks its `modules` option, but calls no
`createWorkerImports` of a module passed there.

A component, such as a WASI executable, a test project or a `Component`, may
reference such a library too. A component has no JavaScript host, so it imports
nothing for a `[JSImport]`: calling one throws `PlatformNotSupportedException`,
as .NET's does outside a browser, and the library's JavaScript modules are
neither bundled nor required. A reachable `[WasmImportLinkage]` import from a
declared module stops the component build with `NW1009`, which names the
function and the module: a component imports host functions through
[WIT](wit-bindings.md), so build a `JsModule`, or set
`<NetWasmRawWasm>true</NetWasmRawWasm>` for an executable.

For an ordinary browser application rather than a worker, reachable
`[JSImport]` declarations require `<NetWasmRawWasm>true</NetWasmRawWasm>`. In a
WASI component, which has no JavaScript host, each one the program reaches
throws `PlatformNotSupportedException` when called and the build warns
`NW1023`.
The same `NetWasmJavaScriptModule` item supplies page-owned modules; in
that boundary the module runs in the page realm and may access the DOM. Follow
the [output-kind walkthrough](sdk-quickstart.md#choose-the-output-kind)
for the raw browser publish settings.

A page starts the published application with the generated `run()` helper.
Browser publish writes `browser/<AssemblyName>.mjs` and its `.d.mts`
declarations next to `deployment.json`. The helper runs only the files of its
own build, which it checks by their digests, and uses the project's arguments,
environment and grants (`NetWasmArgument`, `NetWasmEnvironmentVariable`,
`NetWasmClockGrant`, `NetWasmNetworkPolicy` and `NetWasmRandomness`):

```js
import { run } from "./browser/App.mjs";

const result = await run({
  stdout: line => document.querySelector("#output").append(line, "\n"),
});
if (result.primaryFailure !== null || result.exitCode !== 0) {
  throw new Error(result.primaryFailure?.detail ?? result.primaryFailure?.message);
}
```

Every option is optional. `arguments` replaces the arguments after the program
name, as `Main` receives them. `environment` adds or replaces variables.
`stdout` and `stderr` receive output one line at a time and default to the
console. `signal` is an `AbortSignal` that cancels the run. Each call runs the
program anew, and two calls can run at the same time.

With `NetWasmRawWasm`, `<AssemblyName>.mjs` is the program's whole JavaScript: it
is written for the program, has only what the program uses, and is the only
script the page loads. A program that uses what no JavaScript host serves, or a
clock, random numbers or the network without the project's grant, fails the
build with `NWSDK133`, which names it and what to change.

A command application ends when `Main` returns, and its exports and callbacks
end with it. A page that needs C# to keep answering JavaScript, for example
from event handlers, should publish `<OutputType>JsModule</OutputType>` and
call its exports instead of keeping `Main` alive.

A page that runs a component, which is what an application without
`NetWasmRawWasm` publishes, can also build the request itself and pass it to
`executeNetWasm`, which `browser/netwasm.browser.mjs` exports. The request must
identify the browser deployment, not the separate local deployment. For a
project that copies `index.html` and `app.mjs` to the publish directory, this
`app.mjs` builds the request from the published manifest:

```js
import { executeNetWasm } from "./browser/netwasm.browser.mjs";

const bytes = await (await fetch("./browser/deployment.json")).arrayBuffer();
const manifest = JSON.parse(new TextDecoder().decode(bytes));
const digest = await crypto.subtle.digest("SHA-256", bytes);
const sha256 = Array.from(new Uint8Array(digest),
  byte => byte.toString(16).padStart(2, "0")).join("");

const request = {
  schemaVersion: 1,
  buildFingerprint: manifest.buildFingerprint,
  deploymentManifestSha256: sha256,
  arguments: ["App"],
  environment: [],
  grants: {
    environment: [], preopens: [], network: "denyAll",
    clocks: ["wall", "monotonic"], randomness: true, temporaryDirectory: false, workingDirectory: false,
  },
  applicationImports: [],
};
const sink = Object.freeze({
  write(bytes) { console.log(new TextDecoder().decode(bytes)); },
});
const result = await executeNetWasm({
  request, stdout: sink, stderr: sink, signal: null,
});
if (result.primaryFailure !== null || result.exitCode !== 0) {
  throw new Error(JSON.stringify(result));
}
```

`arguments` is the command line as WASI passes it: the program name first,
then the arguments `Main` receives. `Environment.GetCommandLineArgs()` returns
all of it, as on desktop .NET, and the generated `run()` helper passes the
assembly name as the program name. `arguments: ["App", "--verbose"]` gives
`Main` the one argument `--verbose`.

A failed result names a stable `code` and `message` in `primaryFailure`. When
the host caught an error, the failure also carries `detail`: that error's name
and message on one line, at most 1,024 characters. For example, a deployment
that reads the wall clock fails with
`detail: "TypeError: platform capability 'wallClock' was not granted"` when the
request grants no clocks. Branch on `code` and show `detail` to people. The
local launcher replaces host paths in `detail` with `<host-path>`.

The example grants both clocks, as the SDK's own launchers do: date
formatting and parsing read the wall clock, and timers and `Stopwatch` the
monotonic one. It grants randomness, which the NetWasm runtime uses to seed
string hashing, and no network, environment variables or filesystem mounts.
`workingDirectory` and `temporaryDirectory` mount the program's directory and
a private temporary directory, which only the local launcher does; a browser
request sets both to `false`.
The deployment's `requiredImportModules` lists every platform capability it
can use; a request that leaves one of them ungranted fails with a `detail` that
names it. Enable only the capabilities your application requires. JavaScript
modules supplied through `NetWasmJavaScriptModule` are already bundled by the
SDK; they do not need entries in `applicationImports`. The example hashes the
manifest with `crypto.subtle`, which browsers provide only in a secure context
(HTTPS or `localhost`); a host page served over plain HTTP needs its own
SHA-256.

## Supported signatures

| Boundary | Supported managed signature |
| --- | --- |
| Synchronous `JSImport` | Primitive scalars, dates, their nullables, `string`, `object`, `Exception`, number arrays, reference arrays, spans of numbers, `ArraySegment<T>` of a number, `JSObject`, and supported delegate parameters; the same values except spans and segments, `JSSubscription`, or `void` result |
| Asynchronous `JSImport` | Ordinary `[JSImport]` returning `Task`, `Task<T>`, `ValueTask`, or `ValueTask<T>`, with a synchronous import's parameters except spans; `T` is any synchronous result value |
| Synchronous `JSExport` | Primitive scalar, date, nullable, `string`, `object`, `Exception`, number array, reference array, or `JSObject` parameters; the same result types or `void` |
| Asynchronous `JSExport` | A synchronous export's parameters and a `Task`/`ValueTask` result whose value is `void` or a synchronous export's result type |
| Import callback | A delegate parameter of any import; the callback takes and returns what a synchronous `JSExport` does. An import returning `JSSubscription` takes exactly one |

Primitive scalars are `bool`, signed and unsigned integer types, `char`,
`nint`/`nuint`, `float`, and `double`. Number arrays are one-dimensional
arrays of `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`,
`float`, or `double`. Dates are `DateTime` and `DateTimeOffset`. A nullable
is `T?` of either, such as `int?` or `DateTime?`. Reference arrays are
`string[]`, `JSObject[]` and `object[]`. `JSObject` and
`JSSubscription` own host handles and must be disposed. Disposing a
subscription also releases the managed callback root.

A callback passed to an import that returns anything but `JSSubscription`
belongs to JavaScript, as on .NET: the delegate stays alive while JavaScript
holds the function it received, and is released once JavaScript collects that
function or at once if the import fails. Return `JSSubscription` instead when
C# should decide when the callback ends.

A C# exception that leaves a callback reaches the JavaScript code that called it
as a `NetWasmManagedError`, and the app keeps running, as after an export. A null
delegate arrives as a function too, as on .NET, and calling it throws.

A synchronous `JSImport` whose parameters and result are all primitive scalars
(or `void`) compiles to a direct WebAssembly call into the JavaScript function,
with nothing copied through memory. Use such imports for calls on a hot path.
Anything the function throws, including a result outside the managed type's
range, reaches the caller as a `JSException`. To call a JavaScript function
with plain WebAssembly values instead, see
[Call host functions directly](static-native-interop.md#call-host-functions-directly).

At the JavaScript boundary, 64-bit integers use `bigint`; 32-bit and smaller
integers and floating-point values use `number`. `nint`/`nuint` follow the
guest width. A `char` uses a one-code-unit JavaScript string, `bool` uses a
Boolean. A `DateTime` or `DateTimeOffset` uses a `Date`, as on .NET's
browser runtime: it crosses as whole Unix milliseconds, so ticks below a
millisecond are dropped. A `DateTime` is read as UTC whatever its `Kind`, and
one from JavaScript has `Kind` `Utc`. A `Date` outside the years 1 to 9999
throws `ArgumentOutOfRangeException`. A nullable uses the value's JavaScript
type or `null`, typed `T | null`. Where C# expects a plain scalar or date,
JavaScript's `null` or `undefined` gives its default (`0`, `false`, or
`DateTime.MinValue`), as on .NET's browser runtime, and `undefined` reads as
`null` for a string, an object, an array or a nullable. An export called with
fewer arguments than it declares receives `undefined` for the rest, as on .NET;
more arguments than it declares are an error. A delegate cannot bind
directly to an import that returns a date or a nullable; bind a lambda that
calls it.

An `object` is any JavaScript value, as on .NET's browser runtime. From
JavaScript, a number arrives as `double`, a `bigint` as `long`, a Boolean as
`bool`, a `Date` as `DateTime`, an `Error` as an exception, an array as
`object[]`, a `Uint8Array`, `Int32Array` or `Float64Array` as the matching
array, and any other object or function as a `JSObject`. To JavaScript, a
number, Boolean, string, `char`, date, `JSObject`, exception, number array or
`object[]` crosses as its JavaScript value; a `long` must fit a JavaScript
number exactly, within 2^53 - 1, or the conversion throws
`OverflowException`. A value of any other type crosses as an opaque object
that JavaScript can only pass back, and it arrives as the same .NET object.

`[JSMarshalAs<T>]` with .NET's `JSType` markers is optional. Without one, a
parameter or result crosses as described here. With one, the marker must name
the JavaScript type the value takes, such as `JSType.Promise<JSType.Number>`
for a `Task<int>` or `JSType.Function<JSType.Number, JSType.String>` for a
`Func<int, string>`, or the build fails naming the marker it takes. Only a
`long` has a choice: `JSType.BigInt`, the default, crosses it as a `bigint`,
and `JSType.Number` as a `number`, which must be an integer within 2^53 - 1
both ways. A `void` result takes `JSType.Void`, `JSType.Discard` or
`JSType.DiscardNoWait`.

An `Exception` is an `Error`. An exception that came from JavaScript, a
`JSException`, gives back the original `Error`; any other exception crosses as
an `Error` named `ManagedError` with the exception's message, and it arrives
back as the same exception. A JavaScript value arriving as an exception is a
`JSException` whose message is the value's `toString()`, as on .NET's browser
runtime: an `Error` reads as `Name: message`.

A failed `JSImport` raises the same `JSException`: what the function threw, or
what its Promise rejected with, gives the message, such as
`NotAllowedError: Permission denied` or `AbortError: signal is aborted without
reason`, so a caller can tell `AbortError`, `NotAllowedError` and
`QuotaExceededError` apart. The exception,
`System.Runtime.InteropServices.JavaScript.JSException` as on .NET, keeps the
JavaScript value, which JavaScript gets back unchanged when the exception
crosses to it again, including when it leaves an export: a synchronous export
throws the original error and an async export's Promise rejects with it. A managed exception that crossed to
JavaScript and comes back from a failed import is the original exception, as
on .NET. Two `JSException`s are equal when they hold the same JavaScript
value, or when neither holds one. As on
.NET, a rejection without a reason (or with a falsy one) becomes `new Error()`,
whose message is `Error`; a thrown `null` or `undefined` does the same, where
.NET would return as if the call had succeeded. A value the boundary cannot
convert, such as a string result that is a number, fails the call with the
conversion's error, `NetWasmHostError: ...`. A `JSException`'s `ToString()` is
its message, and its `StackTrace` adds the JavaScript error's stack after the
managed frames, as on .NET. `string[]`,
`JSObject[]` and `object[]` are JavaScript arrays, whose elements must be
strings, objects, or any values, or `null`. Each number array
uses the typed array with the same element type, and, as on .NET's browser
runtime, a plain JavaScript array of numbers entering C# is copied into one:

| C# | JavaScript |
| --- | --- |
| `byte[]` | `Uint8Array` |
| `sbyte[]` | `Int8Array` |
| `short[]` / `ushort[]` | `Int16Array` / `Uint16Array` |
| `int[]` / `uint[]` | `Int32Array` / `Uint32Array` |
| `long[]` / `ulong[]` | `BigInt64Array` / `BigUint64Array` |
| `float[]` / `double[]` | `Float32Array` / `Float64Array` |

A typed array of a different element type is rejected, and `null` maps to a
`null` array. C# always gives JavaScript the typed array. Strings and arrays are copied through the boundary in both
directions, including the value a Promise settles with; arbitrary managed
references are not passed to JavaScript. A `JSObject` that an imported Promise
settles with is owned by the managed task result and must be disposed like any
other `JSObject`.

### Choose a copy or a view

A number array and a span of numbers both reach JavaScript as the same typed
array, but they make a different trade, so choose per parameter:

| C# parameter | JavaScript receives | Cost | Safety |
| --- | --- | --- | --- |
| `T[]` | A copy of the array | One copy per call | Safe: JavaScript owns its copy, can keep it, and its writes never reach .NET |
| `Span<T>` / `ReadOnlySpan<T>` | A view of the span's memory | No copy | Unchecked: valid only during the call, and JavaScript can read and write the application's memory through it |

Use an array unless the copy matters, for example for large buffers on every
frame. A view gives JavaScript direct access to the application's linear
memory: if it keeps the view after the call, or writes through the view of a
`ReadOnlySpan<T>`, it can corrupt the application's data. The damage stays
inside the application; the view cannot reach the page or the browser.

### Pass a buffer without a copy

A synchronous `JSImport` can take a `Span<T>` or `ReadOnlySpan<T>` of any
number-array element type. JavaScript receives the same typed array as for
`T[]`, as a view of the span's memory, so nothing is copied:

```csharp
[JSImport("upload", "app.gl")]
private static extern void Upload(ReadOnlySpan<byte> rgba, int width, int height);
```

```js
export function upload(rgba, width, height) {
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, rgba);
}
```

Writes to the view of a `Span<T>` reach the managed buffer. Never write to the
view of a `ReadOnlySpan<T>`: a typed array cannot be made read-only, and the
memory may hold data that C# treats as immutable. A span over an array,
`stackalloc` memory or `NativeMemory` works the same way. The view is
valid only until the function returns, so copy it with `slice()` to keep the
data. Calling back into .NET can grow memory and detach the view, so read it
before such a call. A span whose start is not a multiple of its element size
cannot be viewed, and the call throws `JSException`. Asynchronous `JSImport`
and `JSExport` do not take spans; use a number array or an `ArraySegment<T>`
instead.

An import can take an `ArraySegment<T>` of the same element types, with or
without `[JSMarshalAs<JSType.MemoryView>]`, as .NET's `MemoryView`. JavaScript
receives an object with .NET's `IMemoryView` members: `set(source, offset)`,
`copyTo(target, offset)`, `slice(start, end)`, `length`, `byteLength`,
`isDisposed` and `dispose()`. It reads and writes the array in place, stays
valid when memory grows, and keeps the array alive until JavaScript disposes
it or collects it, so an asynchronous import can read it after it awaits:

```csharp
[JSImport("write", "app.files")]
private static extern Task WriteAsync(JSObject stream, [JSMarshalAs<JSType.MemoryView>] ArraySegment<byte> data);
```

```js
export async function write(stream, data) {
  await stream.write(data.slice());
  data.dispose();
}
```

A `JSObject` has .NET's property API: `HasProperty`, `GetTypeOfProperty`,
`GetPropertyAsBoolean`, `GetPropertyAsInt32`, `GetPropertyAsDouble`,
`GetPropertyAsString`, `GetPropertyAsJSObject`, `GetPropertyAsByteArray`, the
matching `SetProperty` overloads, and `IsDisposed`. A property reads and
converts as an import's result does, so a missing one is a number's default or
`null`, and a disposed object throws `ObjectDisposedException`.

`JSHost.GlobalThis` is the global object. NetWasm binds a program's modules,
its `NetWasmJavaScriptModule` items and those the host supplies, before the
program starts, so `JSHost.ImportAsync(moduleName, moduleUrl)` completes with
the module already bound under that name, whatever the URL, as .NET's second
import of a module name does. A module the host does not have fails the task
with `JSException`; the build binds a library's static web asset modules for
its `ImportAsync` calls, as [libraries built for the browser](#libraries-built-for-the-browser)
describes. `JSHost.DotnetInstance` and .NET's generated binding types
(`JSFunctionBinding`, `JSMarshalerType`, `JSMarshalerArgument`) throw
`PlatformNotSupportedException`. Without a JavaScript host, as in a WASI
component, `JSHost.GlobalThis`, `JSHost.ImportAsync`, `JSObject`'s property
members and every `[JSImport]` throw `PlatformNotSupportedException` too, as on
.NET's platforms without a browser, so a component can reach them without
importing anything from the JavaScript host. The build warns `NW1023` once for
each such member or import the program reaches;
`NetWasmJavaScriptInteropAsError=true` makes it an error.

### Libraries built for the browser

A library built for `net10.0-browser` carries the bindings .NET's JavaScript
generator wrote for its `[JSImport]` and `[JSExport]` methods. In a program a
JavaScript host runs, a `JsModule` or raw Wasm that a page or Node.js loads,
NetWasm binds them as its own: each import calls the function its module
names, from the modules the program binds, and each export joins the
module's `open()` object, a `Task` result as a Promise. A binding whose shape
NetWasm's interop does not take, such as an export with a delegate parameter,
stays an ordinary method, and the build warns `NW1018`: JavaScript cannot call
that export, and such an import throws `PlatformNotSupportedException`.
Without a JavaScript host, as in a WASI component, the library's imports keep
the generator's bodies, whose binding throws `PlatformNotSupportedException`
as on .NET's platforms without a browser, with warning `NW1023` for each one
the program reaches, and its exports are ordinary methods. Page code reaches a browser library's exports through `open()`, not
.NET's `getAssemblyExports`.

Such a library usually ships its JavaScript as static web assets, files in
its package's `wwwroot` that a site serves at `_content/<PackageId>/<path>`,
and imports them with `JSHost.ImportAsync(moduleName, moduleUrl)` before it
calls them. NetWasm binds a program's modules before it starts, so after the
program compiles the build reads each reachable `ImportAsync` call's module
name and URL and bundles the file the URL names under that name: a package's
static web asset for `_content/<PackageId>/...`, a referenced project's
`wwwroot` for its own `_content` path, and the app's own `wwwroot` for any
other path. A module the program already supplies, as a
`NetWasmJavaScriptModule` item or `HostSupplied`, needs no file. The build must
know each name: a call whose module name is not a constant (a literal, a
`const`, or a parameter every caller passes one for) stops the build with
`NWSDK111`, and a module nothing supplies whose URL is not a constant, is
absolute, or names no file stops it with `NWSDK112`. Both name the calling
method. Two calls that bind one name to different files stop the build with
`NWSDK109`, as a browser would keep whichever import ran first.

An export that takes a `JSObject` receives its own handle to the caller's
object; dispose it when the export no longer needs it. An export that returns
a `JSObject` gives the caller the original JavaScript object and keeps its
managed handle. A JavaScript object cannot be posted between a page and a
worker, so only the page host publishes exports that use `JSObject` or
`JSObject[]`. Selecting the worker host for such an export fails the build
with NWSDK081. An `object`, exception or `object[]` crosses into a worker
when its JavaScript value can be structured-cloned; a call whose value cannot
be fails.

Use ordinary `[JSImport]` for JavaScript Promise results. The
`JSImportPromise` attribute is the compiler's callback-lowered form and is not
the application-facing Promise API.

## Async and failure behavior

An imported Promise completes the task the import returned; see
[when an awaited import resumes](#when-an-awaited-import-resumes).
Exported `Task` and `ValueTask` methods become JavaScript Promises. A managed
fault rejects the Promise; worker clients expose the managed message through
`error.message` and, when available, structured metadata under
`error.managed`.

In the page realm, JavaScript that an import runs may call an export again
before the import returns, for example from an event the import dispatches.
Such calls can nest up to 32 levels. A deeper call throws `NetWasmHostError`,
which the managed caller observes as a `JSException`, and the session remains
usable.

A `JsModule` host does not suspend the guest, so a synchronous .NET call that
must wait for I/O, such as a synchronous socket call, throws
`PlatformNotSupportedException`; await the async API instead. A page and a worker
have no standard input, so `Console.ReadLine` returns null there. File APIs answer without waiting, so `File.ReadAllText`
and the other synchronous file calls work.

Calls in both directions run concurrently: while an asynchronous export awaits,
page code can call it or another export again, in the page realm and in a
worker alike. `dispose()` drains accepted worker calls, while `terminate()`
rejects pending calls and closes immediately. A worker module cannot access the
page DOM because it runs in the worker realm; send a notification or return a
value to page code.

### When an awaited import resumes

Code after `await` on an imported Promise runs inside that Promise's reaction,
before control returns to the browser's event loop. NetWasm guarantees this in
the page and worker hosts.

Other queued work, such as `Task.Run` calls, thread-pool items and the code
after `await Task.Yield()`, runs in batches of up to 30 ms, as on .NET's
browser runtime. A batch runs until no work is queued or 30 ms have passed;
work still queued then continues after the browser has taken a turn of its
event loop, in which the page can render, handle input and run its timers. So
`Task.Yield` may return to the browser, and a loop that awaits `Task.Yield()`
or chains `Task.Run` calls lets the page take a turn about every 30 ms.
`Task.Delay` and other timers always return to the browser. In the node host,
work continues after a turn of Node.js's event loop the same way.

The first rule keeps an IndexedDB transaction open across awaited requests.
IndexedDB commits a transaction once it has no pending request and control
returns to the event loop, so C# can await one request and then issue the next
in the same transaction. Anything else that may return to the browser ends a
transaction that has no request pending, as an awaited timeout does in
JavaScript: a delay, an unrelated Promise, or a `Task.Yield` once the batch is
past 30 ms. Inside a transaction, await only its own requests:

```csharp
var transaction = Store.Begin(database);
await Store.Put(transaction, "a", "1");
var value = await Store.Get(transaction, "a"); // the same transaction
await Task.Delay(1);                           // the browser commits it here
await Store.Put(transaction, "b", "2");        // fails: the transaction has ended
```

A `.then` handler that JavaScript adds to the same Promise after the import
returned runs after the C# continuation.

.NET's own browser runtime batches queued work the same way: its
single-threaded thread pool dispatches for up to 30 ms before it returns to the
browser. Awaited imports differ. In .NET 11 the task an import returns
completes with `RunContinuationsAsynchronously`, and the thread pool runs the
continuation from a zero-delay timer, in a later task. An IndexedDB
transaction has then ended by the first awaited request, a `.then` handler
added later runs before the continuation, and every awaited import waits for a
timer.

### Cancel a call

Cancellation has two halves, and each works the same way in both directions.

**The caller stops waiting.** JavaScript passes `{ signal }` as a trailing
option to any asynchronous export call, on the page or in a worker, and C#
calls `WaitAsync` on the task an asynchronous import returns. Either rejects
at once, with the signal's reason or an `OperationCanceledException`. The call
itself keeps running, and its eventual result is discarded.

```js
const controller = new AbortController();
const report = exports.buildReport(input, { signal: controller.signal });
controller.abort();       // report rejects with an AbortError
```

```csharp
[JSImport("fetchText", "app.net")]
private static extern Task<string> Fetch(string url);

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
var page = await Fetch(url).WaitAsync(timeout.Token);
```

**The callee stops working.** Ask it with an ordinary call in the other
direction. Page code calls an export that cancels a `CancellationTokenSource`,
and the running export returns how far it got. Because calls run
concurrently, this works in a worker too. C# calls an import that aborts the
`AbortController` its JavaScript module holds. In the page realm an
`AbortSignal` can also be passed as a `JSObject`.

```csharp
private static CancellationTokenSource? _job;

[JSExport("run")]
public static async Task<int> Run(int steps)
{
    _job = new CancellationTokenSource();
    var done = 0;
    while (done < steps && !_job.IsCancellationRequested)
    {
        await Task.Delay(100);
        done++;
    }
    return done;
}

[JSExport("cancel")]
public static void Cancel() => _job?.Cancel();
```

The runtime adds nothing beyond this: no cancellation type crosses the
boundary, as in .NET's own browser interop.

## Read and write files the user picked

A browser project whose program uses `System.IO` file APIs gets an in-memory
file system with an empty `/tmp`, where `Path.GetTempPath()` points. The page
module (`open`), a custom host's module, a command's `run` module and a worker
client module also export `mount`, `unmount` and `sync`, which put what the user picked at an
absolute path the program's `File`, `FileStream` and `Directory` calls see:

```js
import { open, mount, sync } from "./browser/Editor.mjs";

const [picked] = await showOpenFilePicker();
await mount("/input/notes.txt", await picked.getFile());      // a File: read-only
await mount("/work", await navigator.storage.getDirectory()); // a handle: read-write

const app = await open();
app.Summarize("/input/notes.txt", "/work/summary.txt");
await sync("/work"); // writes the program's changes back to the directory
```

A `File` or `Blob` mounts read-only, and writing to it throws `IOException`, as
for a read-only mount on Linux. A `FileSystemFileHandle` or
`FileSystemDirectoryHandle`, such as the Origin Private File System's root, is
copied in when mounted and written back by `sync`. A worker client's mounts
reach every worker it creates, including workers started before the mount.

### Use a large file where it is

`mount` copies a file into memory. An app in a worker can read and write a file of
the browser's private file system where it is instead:

```js
import { createWorker, mount, sync, unmount } from "./browser/Editor.worker-client.mjs";

const folder = await navigator.storage.getDirectory();
const video = await folder.getFileHandle("video.bin", { create: true });
const app = await createWorker();
await mount("/work/video.bin", video, { inPlace: true });
await app.Cut("/work/video.bin"); // FileStream reads and writes the file itself
await sync("/work/video.bin");    // the file's contents are on disk
await unmount("/work/video.bin"); // the file is free again
```

- `File`, `FileStream` and libraries that open the path themselves all work, and
  their synchronous methods too.
- The browser locks the file until `unmount` or the worker's end. `mount` fails
  while another tab, worker or mount has it open.
- `mount` fails on a page, for a directory, and for a file the user picked. The
  client may have only one worker while such a file is mounted.
- Give a `FileStream` a buffer of 64 KB or more when it reads much of the file:
  each read goes to the browser.
- If C# learns the file's name only while it runs, open the file in a module of
  the app: see [Files of the private file system](#files-of-the-private-file-system).
- NetWasm's tests cover this in Chromium and Firefox. The WebKit build they run has
  no private file system, so it is untested in Safari.

## Serve the published files

During development, `dotnet run` publishes the project and serves it on
localhost; see [run a browser project](sdk-quickstart.md#run-a-browser-project).
The publish directory is a static site that any static host can serve, over
HTTP or HTTPS, with no cross-origin isolation headers. [Publishing and deployment](deployment.md#serve-the-published-files) covers the
files it holds, MIME types, caching and compression, and
[security](security.md) the Content Security Policy it needs.

## Profile boundary

JavaScript interop is deliberately source-declared and pay-as-you-use. Only
reachable code and the codecs, callbacks, and module providers required by the
declared boundary are retained. Declaring an export makes that method a root.

The current boundary does not provide runtime reflection marshalling, arbitrary
object graphs, automatic POCO serialization, dynamic overload resolution,
instance export discovery, shared managed objects between realms, or browser
main-thread emulation. Use generated JSON contracts or WIT when the boundary is
better represented as data rather than the supported direct ABI.
