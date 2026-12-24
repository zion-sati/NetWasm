// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>The interop types that cross into the program as a handle, each with the helper that checks a value.</summary>
public static class HostHandleTypes
{
    /// <summary>Those whose handle ends once the program read the value.</summary>
    public static FrozenDictionary<string, HostHelper> Passing { get; } = new Dictionary<string, HostHelper>
    {
        ["string"] = Check("checkString"),
        ["any"] = Check("checkAny"),
        ["error"] = Check("checkAny"),
        ["any[]"] = Check("checkArray"),
        ["string[]"] = Check("checkStrings"),
        ["object[]"] = Check("checkObjects"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>All of them. A JSObject keeps the handle of its object.</summary>
    public static FrozenDictionary<string, HostHelper> All { get; } =
        Passing.Append(new("object", Check("checkObject"))).ToFrozenDictionary(StringComparer.Ordinal);

    private static HostHelper Check(string name) => new("host-value-checking.mjs", name);
}
