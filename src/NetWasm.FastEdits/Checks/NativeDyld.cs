// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NetWasm.FastEdits.Checks;

/// <summary>The functions of the loader of macOS for what this process has loaded.</summary>
[SupportedOSPlatform("macos")]
internal static class NativeDyld
{
    [DllImport("/usr/lib/libSystem.dylib", EntryPoint = "_dyld_image_count", ExactSpelling = true)]
    public static extern uint CountImages();

    // Null if there are no longer so many. The text is the loader's own.
    [DllImport("/usr/lib/libSystem.dylib", EntryPoint = "_dyld_get_image_name", ExactSpelling = true)]
    public static extern nint GetImageName(uint index);
}
