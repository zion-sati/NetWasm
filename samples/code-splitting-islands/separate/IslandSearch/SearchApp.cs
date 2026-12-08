// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

// The search island as an application of its own.
public static partial class SearchApp
{
    [JSExport]
    public static string MountSearch(string elementId) => SearchIsland.Mount(elementId);

    [JSExport]
    public static string Search(string query) => SearchIsland.Search(query);
}
