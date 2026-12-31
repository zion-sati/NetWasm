// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace NetWasm.Runtime.Pack.Materialization;

// The cache all of a user's projects share: one directory for each key, laid out as a project's own cache is.
internal static class RuntimeMaterializationSharedCachePaths
{
    // What a project sets in place of a folder to keep no shared cache.
    public const string Off = "none";

    // The cache below the folder a project names, or below the user's local application data when it names none. Null
    // when the project turns the cache off, or the user has no such folder. A relative folder starts at the project.
    public static string? Resolve(string? folder, string projectDirectory) =>
        string.IsNullOrWhiteSpace(folder)
            ? DirectoryUnder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
            : folder.Trim().Equals(Off, StringComparison.OrdinalIgnoreCase)
                ? null
                : DirectoryUnder(Path.GetFullPath(folder.Trim(), projectDirectory));

    // Always a folder of the cache's own: trimming deletes the least recently used folders in it, whatever they hold.
    public static string? DirectoryUnder(string? root) =>
        string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "NetWasm", "runtime-cache");

    public static string Entry(string sharedDirectory, RuntimeMaterializationCacheKey key) =>
        Path.Combine(sharedDirectory, key.Value);
}
