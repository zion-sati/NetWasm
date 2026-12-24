// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel;

public static class CachingWasmToolsFactory
{
    /// <summary>The default capacity of the cache directory, in bytes.</summary>
    public const long DefaultCapacity = 256L * 1024 * 1024;

    public static CachingWasmTools Create(
        IWasmTools tools,
        ExternalToolCommand command,
        string cacheDirectory,
        long capacity = DefaultCapacity) =>
        new(
            tools,
            new WasmToolsCacheKeyBuilder(command, cacheDirectory),
            new WasmToolsCacheLookup(
                new WasmToolsCacheEntryReader(),
                new WasmToolsCacheOutputRestorer(),
                new WasmToolsCacheUseMarker()),
            new WasmToolsCacheStore(
                new WasmToolsCacheEntryWriter(),
                new WasmToolsCacheTrimmer(cacheDirectory, capacity)));

    /// <summary>The cache directory under the user's local application data, or null without one.</summary>
    public static string? DefaultDirectory() =>
        DirectoryUnder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    internal static string? DirectoryUnder(string? root) =>
        string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "NetWasm", "wasm-tools-cache");
}
