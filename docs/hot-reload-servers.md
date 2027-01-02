# Hot reload in your own development server

`dotnet watch` serves a page project with [hot reload](sdk-quickstart.md#hot-reload)
and needs no setup. This page is for a development server of your own: one that
also has your API, renders pages in C#, or belongs to a UI library.

Your server does three things:

1. It **builds** the project with
   `dotnet build -c Debug -p:NetWasmHotReload=true`, first and after each edit.
2. It **serves the files** that the build lists in the site's map.
3. It **says that a build is ready**: an empty message on an event stream.

It writes no JavaScript, changes no page, and need not know what an edit changed.
The build puts a small module into the site's pages, and that module takes the
edit into the running program, which keeps its state, or loads the page again.

## Build

`NetWasmHotReload=true` asks a Debug build for hot reload. Use `dotnet build`:
it copies nothing, and an edit's build does less work than an ordinary one.
`dotnet publish` with the same properties works too, if your server serves a
published folder.

A build that cannot have hot reload says why in one line and goes on:

```text
NetWasm: Hot reload is off: it does not work with code splitting. Set NetWasmCodeSplitting to false while you develop.
```

The page then loads again after each edit instead. Your server does nothing
different.

## Serve the site

Each build writes the site's map, a JSON file. It names the file to serve at
each address, relative to the site's root:

```json
{
  "version": 1,
  "files": {
    "index.html": "/work/App/obj/Debug/net10.0-netwasm/netwasm/hot-reload/files/index.html",
    "app.mjs": "/work/App/app.mjs",
    "browser/App.wasm": "/work/App/bin/Debug/net10.0-netwasm/App.wasm"
  }
}
```

The `NetWasmSiteMap` property says where it is:

```bash
dotnet msbuild App.csproj -getProperty:NetWasmSiteMap -p:Configuration=Debug
```

Read the map again after each build, since an edit can add files. Send the files
with `Cache-Control: no-store`.

An HTML file of the project is served from a copy that has the module in its
head. A page that your server renders needs no change either, as long as it
starts the program with NetWasm's generated module (`browser/<AssemblyName>.mjs`),
which loads the hot reload module itself.

## Say that a build is ready

The page opens an [event stream](https://developer.mozilla.org/docs/Web/API/Server-sent_events)
at `netwasm.hot-reload.events`, in the folder of the generated modules:
`/browser/netwasm.hot-reload.events` for a page project. Keep the stream open, and
send an empty message (`data:` and an empty line) after each successful build. If
a build fails, send nothing.

However many tabs show the site, they share one stream.

A server that already has a connection to its pages can leave the stream out and
call `netwasmHotReload.update()` in the page after each build. The browser then
logs one failed request for the stream.

## A server in Node.js

Start it with the project: `node server.mjs ../App/App.csproj`.

```js
import { execFileSync, spawn } from "node:child_process";
import { readFileSync, watch } from "node:fs";
import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { dirname, extname, resolve } from "node:path";

const project = resolve(process.argv[2]);
const folders = [dirname(project)]; // add the folder of each project it references: resolve("../Shared")
const debug = ["-p:Configuration=Debug", "-p:NetWasmHotReload=true"];
const map = execFileSync("dotnet", ["msbuild", project, "-getProperty:NetWasmSiteMap", ...debug], { encoding: "utf8" }).trim();
const types = { ".html": "text/html", ".css": "text/css", ".js": "text/javascript", ".mjs": "text/javascript", ".wasm": "application/wasm" };
const pages = new Set();
let files = {}, building = false, edited = false, timer;

function build() {
  if (building) { edited = true; return; }
  building = true;
  spawn("dotnet", ["build", project, "-nologo", ...debug], { stdio: "inherit" }).on("close", code => {
    building = false;
    try {
      if (code === 0) {
        files = JSON.parse(readFileSync(map, "utf8")).files;
        for (const page of pages) page.write("data:\n\n");
        if (!server.listening) server.listen(5080, "127.0.0.1", () => console.log("http://localhost:5080/"));
      }
    } catch (error) {
      console.error(error); // another build is writing the map: the next edit reads it
    }
    if (edited) { edited = false; build(); }
  });
}

for (const folder of folders) watch(folder, { recursive: true }, (_, file) => {
  if (/(^|[\\/])(bin|obj)([\\/]|$)/u.test(file)) return;
  clearTimeout(timer);
  timer = setTimeout(build, 100);
});

const server = createServer(async (request, response) => {
  if (!/^localhost(:\d+)?$/u.test(request.headers.host)) { response.writeHead(403).end(); return; }
  let path;
  try {
    path = decodeURIComponent(request.url.split("?")[0].slice(1)) || "index.html";
  } catch {
    response.writeHead(400).end();
    return;
  }
  const headers = { "cache-control": "no-store", "content-type": types[extname(path)] ?? "application/octet-stream" };
  if (path.endsWith("netwasm.hot-reload.events")) {
    response.writeHead(200, { ...headers, "content-type": "text/event-stream" }).write(":\n\n");
    pages.add(response);
    request.on("close", () => pages.delete(response));
  } else {
    // A build may be replacing the file right now.
    const content = Object.hasOwn(files, path) ? await readFile(files[path]).catch(() => null) : null;
    if (content === null) response.writeHead(404).end();
    else response.writeHead(200, headers).end(content);
  }
});
build();
```

## A server in ASP.NET Core

Start it with the project: `dotnet run -- ../App/App.csproj`.

```csharp
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.StaticFiles;

var project = Path.GetFullPath(args[0]);
string[] folders = [Path.GetDirectoryName(project)!]; // add the folder of each project it references: Path.GetFullPath("../Shared")
string[] settings = ["-c", "Debug", "-p:NetWasmHotReload=true"];
var files = new Dictionary<string, string>();
var built = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

async Task<(int Code, string Output)> Run(params string[] arguments)
{
    using var dotnet = Process.Start(new ProcessStartInfo("dotnet", arguments) { RedirectStandardOutput = true })!;
    var output = await dotnet.StandardOutput.ReadToEndAsync();
    await dotnet.WaitForExitAsync();
    return (dotnet.ExitCode, output);
}

async Task Build()
{
    var (code, output) = await Run(["build", project, .. settings]);
    Console.WriteLine(output);
    if (code != 0) return;
    var map = (await Run(["msbuild", project, "-getProperty:NetWasmSiteMap", "-p:Configuration=Debug", "-p:NetWasmHotReload=true"])).Output.Trim();
    files = JsonDocument.Parse(File.ReadAllText(map)).RootElement.GetProperty("files").Deserialize<Dictionary<string, string>>()!;
    Interlocked.Exchange(ref built, new(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();
}

await Build();
var edits = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
foreach (var folder in folders)
{
    var watcher = new FileSystemWatcher(folder) { IncludeSubdirectories = true, EnableRaisingEvents = true };
    FileSystemEventHandler changed = (_, edit) =>
    {
        var parts = edit.FullPath.Split(Path.DirectorySeparatorChar);
        if (!parts.Contains("obj") && !parts.Contains("bin")) edits.Writer.TryWrite(true);
    };
    watcher.Changed += changed;
    watcher.Created += changed;
    watcher.Deleted += changed;
    watcher.Renamed += (sender, edit) => changed(sender, edit);
}
_ = Task.Run(async () =>
{
    await foreach (var _ in edits.Reader.ReadAllAsync())
    {
        await Task.Delay(50); // an editor may write a file in several steps
        try
        {
            await Build();
        }
        catch (Exception error)
        {
            Console.WriteLine(error); // another build is writing the map: the next edit reads it
        }
    }
});

var builder = WebApplication.CreateBuilder();
builder.Configuration["AllowedHosts"] = "localhost";
var app = builder.Build();
var types = new FileExtensionContentTypeProvider { Mappings = { [".mjs"] = "text/javascript" } };

app.MapGet("/{**path}", IResult (string? path, HttpResponse response, CancellationToken closed) =>
{
    if (path?.EndsWith("netwasm.hot-reload.events") == true) return TypedResults.ServerSentEvents(Builds(closed));
    response.Headers.CacheControl = "no-store";
    if (!files.TryGetValue(path ?? "index.html", out var file)) return Results.NotFound();
    return Results.File(file, types.TryGetContentType(file, out var type) ? type : "application/octet-stream");
});
app.Run("http://localhost:5000");

async IAsyncEnumerable<string> Builds([EnumeratorCancellation] CancellationToken closed)
{
    while (true)
    {
        var next = built;
        yield return ""; // the first one at once, for a build the page missed
        await next.Task.WaitAsync(closed);
    }
}
```

Both watch the project's own folder. Add the folder of each project it
references, as the comment shows.

## When the page loads again

The browser's console says in one line what happened to each edit: that it was
applied, or that the page loads again and why. The page loads again when

- the edit is one that [starts the app again](sdk-quickstart.md#hot-reload), such
  as another base type;
- a file of the site other than the program changed: the page, a script, a style
  sheet, or a native library linked into the program;
- the page missed a build, for example because it was still starting.

To save something first, listen for the `netwasm-reload` event. After
`preventDefault()`, loading the page again is up to you:

```js
addEventListener("netwasm-reload", event => {
  event.preventDefault();
  saveDraft(event.detail.reason);
  location.reload();
});
```

`netwasmHotReload.update()` returns what came of a build: `{ outcome }`, which is
`"current"`, `"applied"` or `"reload"`, and mostly a `reason`. For TypeScript, the
build writes the types to `obj/netwasm-hot-reload.d.ts`; add that file to `include`
in your `tsconfig.json`.

## Draw again after an edit

After an edit, new code runs when the program next calls it. A UI library that
wants to draw at once names a type with
`[assembly: MetadataUpdateHandler(typeof(...))]`, as in .NET. Its `ClearCache` and
`UpdateApplication` methods run after each edit.

## Debug builds only

Hot reload needs the `Debug` configuration by name. Any other build, `Release`
included, ignores `NetWasmHotReload=true`, says so in one line, and writes the
same files as without it. If your project calls its development configuration
something else, have your server build with `-c Debug`.

A Debug site with hot reload is not for production. It is not optimized, it holds
the names of your types and methods, and its pages look for a development server.

## Security

A development server serves your source's output to whoever can reach it. Both
servers above listen on this computer only and answer only requests for
`localhost`. Keep both checks. If you use a WebSocket instead of the event stream,
check its `Origin` header too.

A page with a Content-Security-Policy needs `script-src 'self'` for the module and
`connect-src 'self'` for what it reads. Without the second, the console says that
hot reload needs it. Without the first the module cannot run, and only the
browser's own message says so.

A service worker that answers requests from its cache has to let
`netwasm.hot-reload.json`, `*.patch.wasm` and `*.load.wasm` through, unless it
matches whole addresses, queries included.
