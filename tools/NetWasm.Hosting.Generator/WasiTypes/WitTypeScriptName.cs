// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>The spelling of a WIT name in JavaScript.</summary>
internal static class WitTypeScriptName
{
    public static string Pascal(string name) => string.Concat(
        name.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

    public static string Camel(string name)
    {
        var pascal = Pascal(name);
        return char.ToLowerInvariant(pascal[0]) + pascal[1..];
    }
}
