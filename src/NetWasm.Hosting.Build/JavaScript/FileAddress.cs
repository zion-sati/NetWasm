// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>A file's address in JavaScript.</summary>
internal static class FileAddress
{
    // Uri takes the text %41 in a path for the letter A, but leaves %25 alone. No path has a null character, so one stands for
    // the percent sign until the rest is written.
    public static string Of(string path) =>
        new Uri(Path.GetFullPath(path).Replace('%', '\0')).AbsoluteUri.Replace("%00", "%25", StringComparison.Ordinal);
}
