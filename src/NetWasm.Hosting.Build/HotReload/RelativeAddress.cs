// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal static class RelativeAddress
{
    // The address of one file of a site, as a file at another path of it names it.
    public static string From(string sitePath, string target)
    {
        var folders = sitePath.Split('/')[..^1];
        var parts = target.Split('/');
        var shared = 0;
        while (shared < folders.Length && shared < parts.Length - 1 && folders[shared] == parts[shared]) shared++;
        var up = string.Concat(Enumerable.Repeat("../", folders.Length - shared));
        return (up.Length == 0 ? "./" : up) + string.Join('/', parts[shared..].Select(Uri.EscapeDataString));
    }
}
