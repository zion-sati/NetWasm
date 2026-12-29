// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace NetWasm.Runtime.Pack.Materialization;

// The cache all of a user's projects share: one directory for each key, laid out as a project's own cache is.
internal static class RuntimeMaterializationSharedCachePaths
{
    // The directory under the user's local application data, or null without one.
    public static string? DefaultDirectory() =>
        DirectoryUnder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public static string? DirectoryUnder(string? root) =>
        string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "NetWasm", "runtime-cache");

    public static string Entry(string sharedDirectory, RuntimeMaterializationCacheKey key) =>
        Path.Combine(sharedDirectory, key.Value);
}
