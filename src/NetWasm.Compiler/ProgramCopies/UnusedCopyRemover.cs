// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal sealed class UnusedCopyRemover(TimeProvider clock) : IUnusedCopyRemover
{
    // Somebody may be about to put the first file there.
    private static readonly TimeSpan Filling = TimeSpan.FromDays(1);

    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public void Remove(string parent, string first, string? except)
    {
        ArgumentException.ThrowIfNullOrEmpty(parent);
        ArgumentException.ThrowIfNullOrEmpty(first);
        ArgumentOutOfRangeException.ThrowIfEqual(except, "");
        foreach (var copy in Find(new(parent)))
        {
            if (!new CopyName(copy.Name).IsFolder || copy.Name == except || copy.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            try
            {
                var used = new FileInfo(Path.Combine(copy.FullName, first));
                if (!used.Exists && _clock.GetUtcNow() - copy.LastWriteTimeUtc < Filling) continue;
                used.Delete();
                // It removes a link in the folder, not what the link leads to.
                copy.Delete(recursive: true);
            }
            // It is in use, or somebody else removes it.
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static DirectoryInfo[] Find(DirectoryInfo parent)
    {
        try
        {
            return parent.GetDirectories();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
