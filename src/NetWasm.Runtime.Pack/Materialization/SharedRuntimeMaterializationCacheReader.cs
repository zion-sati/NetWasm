// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm.Runtime.Pack.Materialization;

// Reads the project's own cache, then the one all of the user's projects share. The key covers everything the linked
// runtime depends on, so a runtime any project linked is the one this project would link.
internal sealed class SharedRuntimeMaterializationCacheReader(
    IRuntimeMaterializationCacheReader entries,
    IRuntimeMaterializationCacheUseMarker uses,
    string sharedDirectory) : IRuntimeMaterializationCacheReader
{
    private readonly IRuntimeMaterializationCacheReader _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IRuntimeMaterializationCacheUseMarker _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly string _sharedDirectory = !string.IsNullOrWhiteSpace(sharedDirectory)
        ? sharedDirectory
        : throw new ArgumentException("The shared runtime cache needs a directory.", nameof(sharedDirectory));

    public RuntimeMaterializationCacheRead Read(
        string cacheDirectory,
        RuntimeMaterializationCacheSlot slot,
        RuntimeMaterializationCacheKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var own = _entries.Read(cacheDirectory, slot, key);
        if (own.Outcome == RuntimeMaterializationCacheOutcome.Hit)
        {
            return own;
        }
        var entry = RuntimeMaterializationSharedCachePaths.Entry(_sharedDirectory, key);
        var shared = _entries.Read(entry, slot, key);
        if (shared.Outcome != RuntimeMaterializationCacheOutcome.Hit)
        {
            return own;
        }
        _uses.Mark(entry);
        return shared;
    }
}
