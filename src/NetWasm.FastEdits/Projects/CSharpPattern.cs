// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.FastEdits.Projects;

/// <summary>Tells of an item's file, which can have wildcards, whether it can be a C# file.</summary>
internal static class CSharpPattern
{
    public static bool Takes(string include)
    {
        var name = Path.GetFileName(include.Replace('\\', '/'));
        return name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || name.EndsWith('*') || name.EndsWith('?');
    }

    /// <summary>The folder before the first wildcard.</summary>
    public static string Folder(string include)
    {
        var path = include.Replace('\\', '/');
        return path[..(path.LastIndexOf('/', Math.Max(0, path.IndexOfAny(['*', '?']))) + 1)];
    }
}
