# Code splitting

A NetWasm application compiles to one WebAssembly module, which the host downloads
and compiles before `Main` or the first export runs. Code splitting cuts the code
only some feature reaches, such as a page the user may never open or a dialog,
into pieces the host fetches the first time that code runs, as JavaScript's
`import()` loads a module on first use.

The whole program is still compiled as one closed world. The compiler sees every
piece, so it optimizes, devirtualizes and trims as it does without splitting.
Only then does it cut the module into a main module and named pieces. Splitting
does not load assemblies at run time: runtime assembly loading
(`Assembly.Load` of an assembly the build did not compile) stays
[intentionally unsupported](support-status.md#intentionally-unsupported). A piece
holds only code that was compiled with the program.

Code splitting is off by default. It needs NetWasm's JavaScript host, which
fetches the pieces: a JavaScript module (`<OutputType>JsModule</OutputType>`) or a
raw-module command (`<NetWasmRawWasm>true</NetWasmRawWasm>`).

## Two ways to use it

- **Lazy views in a single-page app.** One app, whose shell and first view load
  at once, and whose other pages and dialogs are pieces fetched when the user
  opens them, as `import()` per route does in JavaScript frameworks. See
  [lazy views in a single-page app](#lazy-views-in-a-single-page-app) and
  `samples/code-splitting-lazy-views`.
- **Islands that share one base.** A server-rendered page with several
  interactive islands, each a piece of one build, fetched when it scrolls into
  view. The islands share one runtime, one memory and one collector, and can
  share objects, where separately built islands each bring their own. See
  [islands that share one base](#islands-that-share-one-base) and
  `samples/code-splitting-islands`.

## Marking code to load later

```csharp
using NetWasm.Splitting;

[JSExport]
public static Task<string> OpenReportsPage(int seed) =>
    LazyModule.LoadAsync("reports-page", () => ReportsPage.Render(seed));
```

`LazyModule.LoadAsync(piece, body)` loads the piece if it is not loaded yet, then
runs `body` and gives its result. The build moves into the piece the code that
only the lambda reaches. Code that the main module also reaches stays in the main
module.

| API | What it does |
| --- | --- |
| `LoadAsync<T>(string piece, Func<T> body)` | Loads the piece, then runs `body` and gives its result. |
| `LoadAsync(string piece, Action body)` | Loads the piece, then runs `body`. |
| `LoadAsync<T>(string piece, Func<Task<T>> body)` | Loads the piece, then awaits `body`. |
| `LoadAsync(string piece, Func<Task> body)` | Loads the piece, then awaits `body`. |
| `PreloadAsync(string piece)` | Starts loading the piece without running anything from it, for example when the pointer moves over a link to a lazily loaded page. |
| `IsSplit` | Whether the program was built with code splitting. |

Without code splitting, `LoadAsync` runs its body at once and `PreloadAsync`
completes at once. The same source builds and runs with splitting on or off.

The rules for a call the build can split:

- The piece name is a constant string of 1 to 64 lowercase letters, digits and
  hyphens, starting with a letter or a digit. It names the piece's file.
- The body is a lambda written at the call. A method group or a local function
  can be called from elsewhere too, so the build does not split it. Nor does it
  split a lambda the call also stores in a field (`LoadAsync("p", s_saved = () => ...)`),
  which the program could call before the piece loads.
- Calls with the same name share one piece. A program can have any number of
  pieces.

A call that breaks a rule still runs. Its body stays in the main module, and the
build reports warning `NW1022`.

### Wrapping it in a library

A UI library can offer its own API over `LoadAsync`, such as a lazy route or a
lazy dialog, by marking its method with `[LazyLoadForwarder]`. The attribute names
the parameter that takes the piece name and the one that takes the body:

```csharp
using NetWasm.Splitting;

public static class Lazy
{
    [LazyLoadForwarder(nameof(piece), nameof(body))]
    public static LazyView Load(string piece, Func<View> body, View? fallback = null) =>
        new(piece, body, fallback);
}

// In the app:
Route("/reports", Lazy.Load("reports", () => new ReportsPage(), fallback: Spinner));
```

The build splits a call to the marked method as it splits a call to `LoadAsync`,
under the same rules: a constant piece name and a lambda written at the call.

- The body parameter must come right after the piece parameter. Parameters after
  the body are allowed. Their arguments must be simple values: constants, locals,
  fields, calls and arithmetic, without `?:` or `??` (use a local for those).
- The marked method must run the body only through `LazyModule.LoadAsync`, with the
  same piece name. It may keep both and call `LoadAsync` later, when the route
  opens.
- A `LoadAsync` call that passes on a name and a body it was given, rather than a
  constant and a lambda, is not a split point itself, even when it keeps the body
  in a field or wraps it in a call of its own. The build says nothing about it:
  the split point is the call to the marked method. A lambda written at the call
  is never passed over in silence: it splits, or the build says why not.

## Turning it on

```xml
<PropertyGroup>
  <NetWasmCodeSplitting>true</NetWasmCodeSplitting>
</PropertyGroup>
```

`dotnet build`, `dotnet run` and `dotnet publish` then write each piece beside the
application module, as `<AssemblyName>.<piece>.lazy.wasm`, and list it in
`deployment.json` as a `lazy-piece` artifact with its size and SHA-256. The build
prints the main module's size and each piece's:

```text
NetWasm code splitting: main module 210354 bytes (SplitSample.wasm).
NetWasm code splitting: piece 'reports-page' 91478 bytes (SplitSample.reports-page.lazy.wasm).
NetWasm code splitting: piece 'settings-dialog' 335320 bytes (SplitSample.settings-dialog.lazy.wasm).
```

When some of a piece's functions cannot move (see
[Calls and function indices into pieces](#calls-and-function-indices-into-pieces)),
its line also says how many stay in the main module. The compiler's diagnostic
log (`-p:NetWasmDiagnosticLogPath=<path>`, see [diagnostics](diagnostics.md))
names each one and why.

Serve the pieces with the rest of the deployment, from the same folder. A static
host that precompresses `.wasm` files can compress the pieces too.

`nwc` takes `-codesplitting+`. It writes each unlinked piece beside its output as
`<output stem>.<piece>.piece.wasm`, and lists them in `<output>.lazy-pieces.json`.
The raw link optimizes each piece with the main module's `wasm-opt` settings and
writes `<linked stem>.<piece>.lazy.wasm`. It also removes pieces that an earlier
build wrote and this build did not cut, so a deployment never ships a stale piece.

## How the host loads a piece

`LazyModule.LoadAsync` asks the host whether the piece is loaded. If it is not,
the host:

1. reads the piece as it reads the application module;
2. checks its SHA-256 against the build's, and fails the load if it differs;
3. compiles it and instantiates it against the main module's exports.

A [custom host](javascript-interop.md#load-the-module-yourself) gets the compiled
piece from your `loadPiece` function instead, and checks no digest. The build puts
one id in the main module and its pieces, in the custom section `netwasm.build`.
The host of a JavaScript module refuses a piece whose id differs: a piece calls
the main module's functions by number, so one of another build could call the
wrong ones.

Instantiation fills the piece's slots in the main module's split table, and then
the body runs. These rules apply to every load:

- Loads of one piece that run at the same time share one read.
- A loaded piece stays loaded for the life of the instance.
- A failed load, such as a network error or a digest mismatch, leaves the piece
  unloaded. The awaited `LoadAsync` throws a `JSException` with the host's message,
  and a later call tries again.
- Each instance of the application loads its own pieces, so two `open()` calls
  in a page do not share them.

## Design

### The partition

The compiler analyzes and optimizes the program once as a whole. For each piece,
it then follows the finished method bodies again from the program's roots, with
that piece's lambda bodies replaced: each such body returns a value the analysis
cannot know, which is the program that runs while the piece is not loaded. A
method moves to piece P only if it is missing from P's analysis and present in
every other analysis. A method that two pieces reach, or that the main module
reaches, stays in the main module.

The rule behind this is that code which can run before a piece loads refers only
to code in the main module. A piece's analysis therefore follows the bodies the
build emits and does not optimize them again. The optimizer decides many things
from the whole program, such as which calls to inline, and without the piece it
could decide them another way: a method with few enough callers to be inlined
only when the piece's own call is left out would then look unused in the main
module, which still calls it. The analysis only leaves out code that cannot run
while the piece is not loaded, such as a virtual call whose receiver only the
piece constructs.

A build with two or more pieces also follows the program once with every piece in
place. A method that this analysis does not reach never runs. The program still
refers to it, from code that cannot run, so the build keeps it, in the largest
piece instead of the main module.

A split build follows the program again for every piece, so its compile time
grows with the number of pieces. The analyses are independent and run side by
side, up to four at a time, so the build's peak memory grows with them too. Each
keeps only the methods it reached.

Some methods always stay in the main module: exports, the entry point, module
initializers, native callbacks, host callbacks (JavaScript imports and their
invoke helpers), methods the compiler generates calls to, and
`LazyModule`/`LazyModuleHost`.

Each stand-in body returns a value rather than throwing. Code after the call
therefore stays reachable, as it is once the piece loads. After a body that only
threw, that code would count as unreachable. One effect follows. Code that
runs only after a virtual call whose receiver only the piece constructs counts
as the piece's. That is sound: such code runs only once the piece has made the
receiver, so only after it loaded.

An `await` in an async method calls `LoadAsync` through the runtime-async
lowering's direct-call request. The partition steps over it, so awaited calls
split as plain ones do.

### Calls and function indices into pieces

Splitting does not renumber the main module. Every function keeps its index, so
every call, and every function index held as a value (a delegate's, an `ldftn`,
a vtable slot, an interface dispatch cell), still names the same function.

A function that moved to a piece leaves a stand-in at its index in the main
module. The stand-in has the same type. It reads the piece's slot in the exported
funcref table `netwasm.split.table`. If the slot is null, it calls
`LazyModuleHost.NotLoaded(piece)`, which passes the piece's number to the host
import `split_not_loaded`, and then traps. The host writes the piece's name to
the console and returns. The trap stops the program,
and no `catch` or `finally` sees it. An exception would not be safe there: a
caller of a function that never allocates may hold references the collector
cannot see, so nothing of the program may run after an early call. The loader
stops too, and no load settles after that. Otherwise the stand-in forwards its
arguments with `call_indirect`.

Callers are unchanged. A direct call, an indirect call through the main table, a
delegate invoke and a virtual call all reach the stand-in, and through it the
piece's function. A delegate the piece creates holds the main-module index of
its target's stand-in, so the main module can invoke it after the piece is
loaded. An exception thrown in a piece unwinds through the stand-in into the
main module, and the reverse, because both modules share the managed exception
tag.

A piece imports what it uses from the module `netwasm.split.main`: the memory,
the split table, the exception tags, the globals, and each main-module function
it calls. It fills its slots with an active element segment. The main module
exports those names under the `netwasm.split.` prefix. Some functions cannot
move, and the splitter keeps them in the main module: one that is exported,
started, has its reference taken (`ref.func`), or uses a table, data or element
segment directly. The build's line for the piece counts them.

Statics, string literals and type data live in the main module's memory and
static data. Pieces read and write them there.

### Builds without pieces

The feature switch `NetWasm.Splitting.IsSupported` is the value of
`NetWasmCodeSplitting`. With splitting off, the compiler folds it to false, and
`LoadAsync` compiles to a call of its body. A program that never calls
`LoadAsync` compiles to the same bytes with splitting on or off. The compiler
test `SplittingAProgramThatNamesNoPieceChangesNoByte` checks this at O0 and O2.

`CoreLib` gained the `NetWasm.Splitting` types, which shifted the metadata
tokens of the `CoreLib` types and methods declared after them. A program built
with this `CoreLib` can therefore differ from one built before the feature even
with splitting off, for example in the name-section names of
`<PrivateImplementationDetails>` generic methods, which carry those tokens.

A split build turns off compiled units (`NetWasmCompiledUnits`) and their early
cutoff, because a piece depends on the whole partition. An `O0` build with
splitting on therefore compiles every method on every build.

## Hosts

| Host | Code splitting |
| --- | --- |
| Browser page, JavaScript module (`JsModule`, `NetWasmJavaScriptHosts` `page`) | Supported. End to end in Chromium, Firefox and WebKit (`tests/end-to-end/browser-interop`, kind `split`), with the default collector and with each `NetWasmGarbageCollector` (`Compact`, `NetWasm`, `NetWasmGen`). |
| Worker JavaScript module (`NetWasmJavaScriptHosts` `worker`) | Supported. End to end in the three browsers, with and without splitting (kind `worker`). |
| Browser command (`Exe` with `NetWasmRawWasm` and `NetWasmPublishTarget` `browser`) | Supported. End to end in the three browsers, with and without splitting (kind `command`). |
| Node.js, raw-module command (`Exe` with `NetWasmRawWasm`, `dotnet run` or the published folder) and JavaScript module (`NetWasmJavaScriptHosts` `node`) | Supported. End to end under Node.js on Linux, macOS and Windows (`tests/end-to-end/code-splitting`). |
| Your own loader (`NetWasmJavaScriptHosts` `custom`) | Supported, through `loadPiece`. End to end in Node.js and the three browsers (kind `behavior`). |
| WASI command or Component (Wasmtime, jco, Spin, wasmCloud), WIT worker, plain core module | Not supported: these hosts link one module. The build stops with error `NW1024`. |

## Diagnostics

| Code | When | Meaning |
| --- | --- | --- |
| `NW1022` warning | A `LoadAsync` call, or a call to a method marked `[LazyLoadForwarder]`, breaks a rule above: its body is not a lambda written at the call, or the call also stores it in a field; its piece name is not a constant string, or not a valid name; the piece would be empty; a marked method has no parameter by the name given, or its body parameter does not follow its piece parameter; or nothing in the program loads a piece (no call reaches `LoadAsync` or `PreloadAsync`). | The call runs its body from the main module. The program behaves the same, without the size saving. |
| `NW1024` error | `nwc -codesplitting+` for a plain core module, or for a WIT world without the JavaScript export boundary. | No host would load the pieces. |
| `NWSDK114` error | A piece the build's piece list names has no module beside the application (deleted after the build), or the list cannot be read. | The build deploys the pieces the list names, not the files that happen to be in the folder. Rebuild the project. |

## Limits

- A piece's code is reached only through `LoadAsync`'s lambda. Pieces do not nest.
  Code that two pieces reach stays in the main module, so it is fetched up front.
- A piece's stand-ins stay in the main module, and so do its vtable entries and
  type data. Each moved function leaves a small function behind.
- Type symbols (`<assembly>.wasm.type-symbols`) and method symbols describe the
  whole program and load with the main module.
- Debug information (`NetWasmDebugInfo`) is not qualified for split builds. A
  piece carries no name section and no DWARF, so a debugger or a browser's stack
  shows a piece's functions by index.
- Pieces are not shared between instances or between applications.

## Lazy views in a single-page app

`samples/code-splitting-lazy-views` is a single-page app. Its shell and first
view, a home view, are in the main module. A reports page (LINQ grouping,
statistics and number formatting) and a settings dialog (regular expressions)
are each in a piece of their own, fetched the first time the user opens them.
Moving the pointer over the settings button calls `PreloadAsync`, so the
dialog's piece is usually there by the click. It is what `import()` per route or
per dialog does in JavaScript frameworks. Its `measure.mjs` takes
the sample published with splitting on and off. From the sample's folder, set up
as its README describes:

```sh
dotnet publish -c Release -o out/split
dotnet publish -c Release -o out/unsplit -p:NetWasmCodeSplitting=false
node measure.mjs out/split out/unsplit 15 chromium,firefox,webkit
```

Sizes (Release, Oz, wasm32; brotli at quality 11):

| Module | Raw bytes | Brotli bytes |
| --- | --- | --- |
| Unsplit `SplitSample.wasm` | 568,392 | 161,226 |
| Split `SplitSample.wasm` (main) | 210,354 | 69,052 |
| `reports-page` piece | 91,478 | 27,625 |
| `settings-dialog` piece | 335,320 | 82,160 |

The main module is 63% smaller (57% compressed). The three split files total
637,152 bytes, 12% more than the unsplit module, mostly stand-ins and imports.

Timings are medians of 15 page loads, each in a new browser context with nothing
cached, served from localhost. The page measures the time to its first run
(the host's import, `open()` and the home view). It then measures the first and
the second opening of each lazy view:

| Browser | Build | First run | Reports, first | Reports, again | Settings, first | Settings, again |
| --- | --- | --- | --- | --- | --- | --- |
| Chromium | split | 20.7 ms | 6.6 ms | 0.3 ms | 6.7 ms | 0.1 ms |
| Chromium | unsplit | 20.1 ms | 3.1 ms | 0.2 ms | 4.0 ms | 0.0 ms |
| Firefox | split | 42 ms | 8 ms | 0 ms | 9 ms | 0 ms |
| Firefox | unsplit | 43 ms | 0 ms | 0 ms | 0 ms | 0 ms |
| WebKit | split | 40 ms | 11 ms | 1 ms | 7 ms | 0 ms |
| WebKit | unsplit | 40 ms | 4 ms | 1 ms | 1 ms | 0 ms |

From localhost, the smaller main module saves nothing measurable, though the
browser compiles 210 KB rather than 568 KB. The first opening of a lazy view
pays to fetch and compile its piece, 7 to 11 ms here. On a slow connection the download
dominates. With Chromium throttled to 4 Mbit/s and 40 ms latency
(`node measure.mjs out/split out/unsplit 5 chromium 4000`):

| Build | First run | Reports, first | Settings, first |
| --- | --- | --- | --- |
| split | 1,564 ms | 248 ms | 733 ms |
| unsplit | 2,262 ms | 4.9 ms | 6.7 ms |

The split page starts 31% sooner, and each view costs its download when it first
opens. Call `PreloadAsync` when the user is likely to open a view, as the sample
does when the pointer moves over its button.

## Call overhead

A call from the main module into a loaded piece goes through the stand-in: a
table read, a null check and an indirect call. The compiler test
`CodeSplittingCallOverheadTests` measures it. It runs 200 million calls of a
method that devirtualizes to a direct call, under Node, built split and unsplit
at O2. Run it with:

```sh
dotnet test tests/NetWasm.Compiler.Tests --filter "FullyQualifiedName~CodeSplittingCallOverheadTests" --logger "console;verbosity=detailed"
```

| Call | macOS | Linux virtual machine on the same Mac |
| --- | --- | --- |
| Direct (unsplit) | 2.71 ns | 4.82 ns |
| Through a stand-in (split) | 13.23 ns | 5.38 ns |

A call into a piece costs about 11 ns more on macOS and 0.6 ns more in the
virtual machine, with the same processor and the same Node.js version. We don't
know the reason for the difference yet. Calls inside a piece are direct.
Calls from a piece into the main module go through the piece's imports, and
each piece is optimized on its own, so `wasm-opt` cannot inline main-module
code into a piece. That cost has not been measured yet.

These numbers come from an Apple M1 Max on macOS 27.2.1, with Node 26.7 and
Playwright 1.62.1: Chromium 151, WebKit 26.5 and Firefox 159 (Playwright
1.62.1's own Firefox 153 does not start on that macOS), on 25 December 2026. The
call overhead is the median of three runs on macOS and the fastest of five in the
virtual machine.
Expect other machines and networks to differ; compare split and unsplit on your
own.

## Trying it

`samples/code-splitting-lazy-views/README.md` and
`samples/code-splitting-islands/README.md` build, publish and run the samples.
