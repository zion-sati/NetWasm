# NetWasm.Compiler.Browser

`NetWasm.Compiler.Browser` provides the virtual-input compiler boundary used by
browser and WebAssembly hosts. Callers supply managed assemblies, references,
WIT documents and source metadata as owned byte arrays; the adapter returns
diagnostics and compiler artifacts without reading arbitrary host paths.

The package carries the closed NetWasm compiler assembly dependency set needed
by that adapter. Hosts remain responsible for supplying Roslyn and for enforcing
their own memory, time, source-size and capability limits.

Create one `BrowserCompilerSession` per retained compiler worker and reuse it for
sequential calls. The static `BrowserCompiler.Compile` entry point remains
available for one-shot compilation.

`BrowserHostPrograms.Write` writes the JavaScript host of a linked raw module. It
takes the compilation's interop manifest, the module, and the URL of the folder
with NetWasm.Hosting's JavaScript, and returns the module to run and the source
of a JavaScript module that exports `createHost(module, options)`:

```js
const url = URL.createObjectURL(new Blob([source], { type: "text/javascript" }));
const { createHost } = await import(url);
const app = await createHost(await WebAssembly.compile(module), { modules: { page } });
```

`modules` holds the modules the program's `[JSImport]` methods name. The app has
the program's exports as its methods, and `close()`.

This host's files answer at once. Set `CompilerOptions.HostFilesAnswerAtOnce` for a
program that it runs, and the module leaves out the code that waits for files. It
also takes console output with one call: set `CompilerOptions.HostTakesOutput`
unless `modules` serves `wasi:cli/stdout` or `wasi:cli/stderr`, and the module
leaves out the code that writes to WASI's streams.

A page with a Content Security Policy needs `blob:` in `script-src` for this
import, beside `'wasm-unsafe-eval'` and the origin of the hosting folder. The
pages that `dotnet publish` writes for JavaScript module apps don't need `blob:`.

An `O0` compilation can reuse each method's compiled code from the session's last
compilation: set `CompilerOptions.CompiledUnits` and give
`CompilerOptions.IntermediateOutputPath` a name for the units (the session keeps
them in memory under that name, never on a file system). A reused method is one
whose inputs and every fact its code was built from still hold. To keep units
beyond the session, store `ExportCompiledUnits(name)` (for example in IndexedDB)
and pass it to `ImportCompiledUnits(name, units)` in a later session; units from
another compiler version are not reused. `CompiledUnitSummary(name)` reports what
the last compilation reused.
