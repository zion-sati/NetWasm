# Code splitting sample: lazy views in a single-page app

A single-page app whose shell and first view are in the main module, and whose
reports page and settings dialog are pieces the browser fetches the first time
you open them. Moving the pointer over the settings button preloads the dialog's
piece with `LazyModule.PreloadAsync`. It is what `import()` per route or per
dialog does in JavaScript frameworks. See
[lazy views in a single-page app](../../docs/code-splitting.md#lazy-views-in-a-single-page-app);
[code-splitting-islands](../code-splitting-islands/README.md) is the other way to
use code splitting.

- `Program.cs` exports the home view, `OpenReportsPage` and `CheckSettings`. The
  last two call `LazyModule.LoadAsync` with the pieces `reports-page` and
  `settings-dialog`.
- `app.mjs` wires the buttons and logs each piece as the page fetches it. Moving
  the pointer over the settings button preloads the dialog's piece.
- `measure.mjs` measures sizes and timings, split against unsplit.

## Build, publish and run

The sample needs a NetWasm SDK with code splitting, 0.17.0 or later. The
repository's own `global.json` pins the SDK its build uses, so copy this folder
out of the repository first and give it a `global.json` naming the NetWasm SDK:

```json
{ "msbuild-sdks": { "NetWasm.Sdk": "0.17.0" } }
```

To try packages built from this repository, name their version instead and add
their folder as a package source in a `NuGet.Config` beside the project.

The project turns `NetWasmCodeSplitting` on. From that folder:

```sh
dotnet build
dotnet publish -c Release -o out/split
```

The build prints the sizes:

```text
NetWasm code splitting: main module 232785 bytes (SplitSample.wasm).
NetWasm code splitting: piece 'reports-page' 103328 bytes (SplitSample.reports-page.lazy.wasm).
NetWasm code splitting: piece 'settings-dialog' 349039 bytes (SplitSample.settings-dialog.lazy.wasm).
```

`out/split` holds `index.html`, `app.mjs` and `browser/`: the main module, both
pieces, `deployment.json` and the JavaScript host. Serve the folder over HTTP,
for example with `npx http-server out/split`, and open it. A page opened from
`file://` cannot fetch modules. The log under the page shows each piece as it
arrives.

## Compare with one module

```sh
dotnet publish -c Release -o out/unsplit -p:NetWasmCodeSplitting=false
node measure.mjs out/split out/unsplit 15 chromium,firefox,webkit
```

`measure.mjs` needs Playwright and its browsers from the repository root
(`npm ci`, then `npx playwright install chromium firefox webkit`). A fifth
argument, a bandwidth in kilobits per second, throttles Chromium's downloads.
The results on one machine are in
[code splitting](../../docs/code-splitting.md#lazy-views-in-a-single-page-app).
