// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Builds;

internal sealed class InputStateFinder(IFileStateReader files, IFileDigester digests, TimeProvider clock) : IInputStateFinder
{
    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IFileDigester _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public ImmutableDictionary<string, FileState> Find(InputsNote note, IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(paths);
        var states = ImmutableDictionary.CreateBuilder<string, FileState>();
        foreach (var path in paths)
        {
            if (note.Files.TryGetValue(path, out var noted)) states[path] = IsStill(note, path, noted) ? noted.State : FileState.Unknown;
            else if (_files.Read(path) is { } state) states[path] = state.Written < note.Started || OwnFolder.Has(note, path) ? state : FileState.Unknown;
        }
        return states.ToImmutable();
    }

    // Any other change shows in the state. A young file could still be saved again and have the same one, but not in the
    // project's own folder, where only builds write.
    private bool IsStill(InputsNote note, string path, NotedInput noted) =>
        noted.Digest is not { } digest ||
        ((OwnFolder.Has(note, path) || _clock.GetUtcNow().UtcDateTime - noted.State.Written >= SourceRefresher.Young) && _digests.Digest(path) == digest);
}
