// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeMaterializationCacheTrimmer(long capacityBytes, Action<DirectoryInfo>? delete = null)
    : IRuntimeMaterializationCacheTrimmer
{
    // Links are not followed, and what another user owns is passed over.
    private static readonly EnumerationOptions Entries = new() { AttributesToSkip = FileAttributes.ReparsePoint };

    private static readonly EnumerationOptions OwnFiles = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    private readonly Action<DirectoryInfo> _delete = delete ?? (static entry => entry.Delete(recursive: true));
    private readonly long _capacityBytes = capacityBytes > 0
        ? capacityBytes
        : throw new ArgumentOutOfRangeException(nameof(capacityBytes));

    public void Trim(string sharedDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sharedDirectory);
        try
        {
            var entries = new DirectoryInfo(sharedDirectory).EnumerateDirectories("*", Entries)
                .Select(entry => (Entry: entry, Used: entry.LastWriteTimeUtc,
                    Bytes: entry.EnumerateFiles("*", OwnFiles).Sum(file => file.Length)))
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
                if (Deleted(entry))
                {
                    total -= bytes;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Builds share the directory, so another one may be trimming it. A later one trims it.
        }
    }

    // An entry that stays, because a build reads it or another user wrote it, does not keep the ones after it.
    private bool Deleted(DirectoryInfo entry)
    {
        try
        {
            _delete(entry);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
