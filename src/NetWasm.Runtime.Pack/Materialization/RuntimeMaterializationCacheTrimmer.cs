// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeMaterializationCacheTrimmer(long capacityBytes) : IRuntimeMaterializationCacheTrimmer
{
    private readonly long _capacityBytes = capacityBytes > 0
        ? capacityBytes
        : throw new ArgumentOutOfRangeException(nameof(capacityBytes));

    public void Trim(string sharedDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sharedDirectory);
        try
        {
            var entries = new DirectoryInfo(sharedDirectory).EnumerateDirectories()
                .Select(entry => (Entry: entry, Used: entry.LastWriteTimeUtc,
                    Bytes: entry.EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length)))
                .OrderBy(entry => entry.Used)
                .ToList();
            var total = entries.Sum(entry => entry.Bytes);
            if (total <= _capacityBytes)
            {
                return;
            }
            // Down to three quarters, so the next build does not trim again.
            var target = _capacityBytes / 4 * 3;
            foreach (var (entry, _, bytes) in entries)
            {
                if (total <= target)
                {
                    break;
                }
                entry.Delete(recursive: true);
                total -= bytes;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Builds share the directory, so another one may be trimming it or reading an entry. A later one trims it.
        }
    }
}
