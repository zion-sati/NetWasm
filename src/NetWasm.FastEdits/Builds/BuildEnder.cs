// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Builds;

internal sealed class BuildEnder(IFileLocker locks) : IBuildEnder
{
    // Only another build can have it, for a moment.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));

    public void End(string folder, SessionNote note)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(note);
        // It was cleaned.
        if (!Directory.Exists(folder)) return;
        using var taken = _locks.Lock(Path.Combine(folder, EditLockNames.Edit), Limit);
        if (taken is null || !File.Exists(Path.Combine(folder, BuildMark.Name(note.Identity)))) return;
        OwnFileReplacer.Replace(Path.Combine(folder, SessionNoteReader.FileName), JsonSerializer.SerializeToUtf8Bytes(note, SessionNoteJsonContext.Default.SessionNote));
    }
}
