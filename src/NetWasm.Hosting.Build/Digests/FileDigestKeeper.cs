// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Hosting.Build.Digests;

internal sealed class FileDigestKeeper(BuildFileDigests build, IFileStampReader stamps, IFileDigestNotesWriter writer) : IFileDigestKeeper
{
    private readonly BuildFileDigests _build = build ?? throw new ArgumentNullException(nameof(build));
    private readonly IFileStampReader _stamps = stamps ?? throw new ArgumentNullException(nameof(stamps));
    private readonly IFileDigestNotesWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public void Keep()
    {
        if (_build.Added.Count == 0) return;
        var files = new Dictionary<string, RememberedDigest>(_build.Added, StringComparer.Ordinal);
        // A file that is gone would stay in the notes, and one with a new name at each build would make them grow.
        foreach (var (path, digest) in _build.Noted!)
            if (!files.ContainsKey(path) && _stamps.Read(path) is not null) files.Add(path, digest);
        _writer.Write(files);
    }
}
