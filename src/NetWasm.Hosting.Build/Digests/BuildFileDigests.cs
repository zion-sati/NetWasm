// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Hosting.Build.Digests;

// The digests one build knows, by full path: those an earlier build noted, null where a build notes none, and those of the files
// this build read itself.
internal sealed class BuildFileDigests(IFileDigestNotesReader notes)
{
    private readonly IFileDigestNotesReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private IReadOnlyDictionary<string, RememberedDigest>? _noted;

    // Read when a file is first looked up: a task has its properties only then.
    public IReadOnlyDictionary<string, RememberedDigest>? Noted => _noted ??= _notes.Read();

    public Dictionary<string, RememberedDigest> Added { get; } = new(StringComparer.Ordinal);
}
