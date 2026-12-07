// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using NetWasm.Splitting;

// Three interactive islands on one server-rendered page, as pieces of one build that share one base: the runtime,
// CoreLib, the libraries more than one island uses, one memory and one collector (docs/code-splitting.md, "Islands
// that share one base"). The page opens the module once; each Mount export loads its island's piece the first time
// the island scrolls into view, and gives the island's markup for the element whose id it is given. The search island
// sets FilterState, an object of the main module, and the table island reads it: no JSON crosses between them.
public static partial class Islands
{
    [JSExport]
    public static bool IsSplit() => LazyModule.IsSplit;

    [JSExport]
    public static Task<string> MountTable(string elementId) =>
        LazyModule.LoadAsync("island-table", () => TableIsland.Mount(elementId));

    [JSExport]
    public static Task<string> MountSearch(string elementId) =>
        LazyModule.LoadAsync("island-search", () => SearchIsland.Mount(elementId));

    [JSExport]
    public static Task<string> MountForm(string elementId) =>
        LazyModule.LoadAsync("island-form", () => FormIsland.Mount(elementId));

    // The table island's rows for the filter the search island last set.
    [JSExport]
    public static Task<string> RefreshTable() => LazyModule.LoadAsync("island-table", () => TableIsland.Render());

    [JSExport]
    public static Task<string> Search(string query) =>
        LazyModule.LoadAsync("island-search", () => SearchIsland.Search(query));

    [JSExport]
    public static Task<string> SubmitOrder(string email, string product, string quantity) =>
        LazyModule.LoadAsync("island-form", () => FormIsland.Submit(email, product, quantity));

    // The filter, read from the main module: the state the islands share is the main module's.
    [JSExport]
    public static string CurrentFilter() => FilterState.Text;

    // Starts fetching an island's piece, for example when the pointer moves over the island.
    [JSExport]
    public static Task Preload(string piece) => LazyModule.PreloadAsync(piece);
}
