// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NetWasm.Hosting.Build.Digests;

// `path` gives the file of the notes, and null or nothing in a build that notes none.
internal sealed class FileDigestNotesReader(Func<string?> path) : IFileDigestNotesReader
{
    private readonly Func<string?> _path = path ?? throw new ArgumentNullException(nameof(path));

    public IReadOnlyDictionary<string, RememberedDigest>? Read()
    {
        if (_path() is not { Length: > 0 } path) return null;
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), FileDigestNotesJsonContext.Default.FileDigestNotes) is
            { Format: FileDigestNotes.CurrentFormat, Files: { } files } && files.Values.All(static file => file is not null && IsDigest(file.Digest))
                ? files
                : new Dictionary<string, RememberedDigest>();
        }
        // The notes only save time: the build reads the files again.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Dictionary<string, RememberedDigest>();
        }
    }

    private static bool IsDigest(string? digest) =>
        digest is { Length: 64 } && digest.All(static digit => char.IsAsciiHexDigitLower(digit));
}
