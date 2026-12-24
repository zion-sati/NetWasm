// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>The functions of the host that the program's runtime imports, by name.</summary>
internal static class HostRuntimeFunctions
{
    /// <summary>Those every host has.</summary>
    public static FrozenSet<string> Shared { get; } = new[]
    {
        "capture_managed_exception_v1", "interop_copy_string_utf16", "interop_release_handle", "interop_string_length",
        "raise_terminal_exception", "report_terminal_exception_v2",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Those a host has when its program imports them.</summary>
    public static FrozenDictionary<string, string> OnDemand { get; } = new Dictionary<string, string>
    {
        ["interop_release_subscription"] = "host.handles.releaseSubscription",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
