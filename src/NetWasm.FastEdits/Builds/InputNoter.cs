// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Builds;

internal sealed class InputNoter(IFileStateReader files, IFileDigester digests, TimeProvider clock) : IInputNoter
{
    // MSBuild reads the project's own file shortly before it can tell the time.
    private static readonly TimeSpan BeforeTheFirstTime = TimeSpan.FromSeconds(1);

    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IFileDigester _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public InputsNote Note(InputsNote note, IEnumerable<string> paths, DateTime? read)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(paths);
        var noted = note.Files.ToBuilder();
        foreach (var path in paths.Where(path => !note.Files.ContainsKey(path)))
        {
            if (_files.Read(path) is { } state) noted[path] = Take(path, state, OwnFolder.Has(note, path) ? read : read - BeforeTheFirstTime);
        }
        return note with { Files = noted.ToImmutable() };
    }

    private NotedInput Take(string path, FileState state, DateTime? read)
    {
        if (state.Written >= read) return new(FileState.Unknown, null);
        if (_clock.GetUtcNow().UtcDateTime - state.Written >= SourceRefresher.Young) return new(state, null);
        return _digests.Digest(path) is { } digest ? new(state, digest) : new(FileState.Unknown, null);
    }
}
