// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace NetWasm.Hosting.Build.Digests;

// Writes the notes whole, through a file of its own, so that no build reads part of them.
internal sealed class FileDigestNotesWriter(Func<string?> path) : IFileDigestNotesWriter
{
    private readonly Func<string?> _path = path ?? throw new ArgumentNullException(nameof(path));

    public void Write(IReadOnlyDictionary<string, RememberedDigest> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (_path() is not { Length: > 0 } path) return;
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(
                new(FileDigestNotes.CurrentFormat, files), FileDigestNotesJsonContext.Default.FileDigestNotes));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next build reads the files again.
            Discard(temporary);
        }
    }

    private static void Discard(string temporary)
    {
        try
        {
            File.Delete(temporary);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Its folder was not made or takes no changes: the notes only save time, so a build does not fail over them.
        }
    }
}
