// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace NetWasm.Runtime.Pack.Materialization;

// Writes a linked runtime to the cache all of the user's projects share as well as to the project's own.
internal sealed class SharedRuntimeMaterializationCacheWriter(
    IRuntimeMaterializationCacheWriter entries,
    IRuntimeMaterializationCacheTrimmer trimmer,
    string sharedDirectory) : IRuntimeMaterializationCacheWriter
{
    private readonly IRuntimeMaterializationCacheWriter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IRuntimeMaterializationCacheTrimmer _trimmer = trimmer ?? throw new ArgumentNullException(nameof(trimmer));
    private readonly string _sharedDirectory = !string.IsNullOrWhiteSpace(sharedDirectory)
        ? sharedDirectory
        : throw new ArgumentException("The shared runtime cache needs a directory.", nameof(sharedDirectory));

    public void Write(
        string cacheDirectory,
        RuntimeMaterializationCacheSlot slot,
        RuntimeMaterializationCacheKey key,
        byte[] bytes,
        string sha256,
        RuntimeNativeCacheEvidence? nativeEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        try
        {
            _entries.Write(RuntimeMaterializationSharedCachePaths.Entry(_sharedDirectory, key), slot, key, bytes, sha256,
                nativeEvidence);
            _trimmer.Trim(_sharedDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The project's own cache does not need the shared one.
        }
        _entries.Write(cacheDirectory, slot, key, bytes, sha256, nativeEvidence);
    }
}
