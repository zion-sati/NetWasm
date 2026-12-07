# Code splitting sample: islands that share one base

A page that looks server-rendered: plain HTML, with three interactive islands
further down. Each island is a piece of one NetWasm build, fetched when the
island scrolls into view (or when the pointer moves over it). The three islands
run in one instance of the program, so they share one runtime, one CoreLib, the
libraries more than one of them uses, one linear memory and one collector. See
[islands that share one base](../../docs/code-splitting.md#islands-that-share-one-base);
[code-splitting-lazy-views](../code-splitting-lazy-views/README.md) is the other
way to use code splitting.

- `Islands/` holds the islands' C#: a chart-like table of stock by category
  (`TableIsland`, LINQ grouping and number formatting), a search box
  (`SearchIsland`, LINQ filtering and ordering) and an order form whose
  validation runs in C# (`FormIsland`, regular expressions). `Catalog.cs` holds
  what they share: the catalog and `FilterState`, the filter the search island
  sets and the table island reads.
- `Program.cs` exports `MountTable`, `MountSearch` and `MountForm`, each taking
  the id of the island's element and giving its markup. Each calls
  `LazyModule.LoadAsync` with the island's piece: `island-table`,
  `island-search` or `island-form`.
- `app.mjs` mounts each island when an `IntersectionObserver` sees it, and wires
  its events. Typing in the search box filters the table: the search island sets
  `FilterState` in C#, and the table island reads it there.
- `separate/` builds the same three islands as three separately built
  applications, for comparison. `host-separate.mjs` opens each one when its
  island is first needed, and passes the search box's query to the table
  application itself, since separately built islands share no objects.
- `publish.mjs` publishes the page as one split build, as one unsplit build and
  as three separate builds. `measure.mjs` compares them.

## Build, publish and run

The sample needs a NetWasm SDK with code splitting, 0.17.0 or later. The
repository's own `global.json` pins the SDK its build uses, so copy this folder
out of the repository first and give it a `global.json` naming the NetWasm SDK:

```json
{ "msbuild-sdks": { "NetWasm.Sdk": "0.17.0" } }
```

To try packages built from this repository, name their version instead and add
their folder as a package source in a `NuGet.Config` beside the project. Then:

```sh
node publish.mjs
npx http-server out/split
```

`out/split` holds `index.html`, `app.mjs`, `islands-host.mjs` and `browser/`:
the main module, the three pieces, `deployment.json` and the JavaScript host.
Open the page and scroll: the log at the bottom shows each island as it becomes
interactive, and the browser's network panel shows each piece arriving as its
island comes into view. A page opened from `file://` cannot fetch modules.

## Mounting islands in a server-rendered page

Any server that writes HTML can host the islands: Razor Pages, MVC views, a
static site generator or a plain HTML file. The server renders each island's
placeholder, an element with an id and whatever the page should show before the
island runs, and the page loads one script:

```html
<section id="island-search" data-island="search">Search loads when you scroll here.</section>
<script type="module" src="/app.mjs"></script>
```

In Razor, the placeholder is ordinary markup, and the published `browser/`
folder, `app.mjs` and `islands-host.mjs` are static files under `wwwroot`:

```cshtml
<section id="island-table" data-island="table">
  <p>@Model.ProductCount products in @Model.CategoryCount categories.</p>
</section>
```

The islands belong to one build: they are deployed together, from one
`deployment.json`, and a change to any of them is a new build of all of them.
Islands that different teams deploy on their own schedules are separate
applications, as in `separate/`.

## Compare with separately built islands

```sh
node measure.mjs out/split out/separate 15 chromium,firefox,webkit
node measure.mjs out/split out/separate 5 chromium 4000
```

`measure.mjs` needs Playwright and its browsers from the repository root
(`npm ci`, then `npx playwright install chromium firefox webkit`). A fifth
argument, a bandwidth in kilobits per second, throttles Chromium's downloads
with 40 ms of latency. It reports the bytes the page fetches with no island in
view and with all three in view, raw and brotli-compressed, how many NetWasm
bases the page runs and their linear memory together, and the median time to
the first island and to all three being interactive.
