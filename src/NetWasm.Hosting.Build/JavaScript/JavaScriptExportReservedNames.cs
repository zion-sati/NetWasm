// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Names a generated host may not use for an export.</summary>
internal static class JavaScriptExportReservedNames
{
    public static IReadOnlySet<string> Page { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "__proto__",
        "close",
        "constructor",
        "failure",
        "prototype",
        "then",
    };

    public static IReadOnlySet<string> Worker { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "__proto__",
        "constructor",
        "dispose",
        "prototype",
        "terminate",
        "then",
    };
}
