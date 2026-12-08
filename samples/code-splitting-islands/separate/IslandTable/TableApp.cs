// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

// The table island as an application of its own. Its FilterState is its own copy, so the page passes it the search
// island's query (SetFilter) before it refreshes.
public static partial class TableApp
{
    [JSExport]
    public static string MountTable(string elementId) => TableIsland.Mount(elementId);

    [JSExport]
    public static void SetFilter(string query) => FilterState.Set(query);

    [JSExport]
    public static string RefreshTable() => TableIsland.Render();
}
