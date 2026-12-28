// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

/// <param name="folder">The folder of the project's edits. The note is in it, and does not say where that is.</param>
internal sealed class SessionNoteReader(string folder, IOwnFileReader files) : ISessionNoteReader
{
    public const string FileName = "fast-edit.json";

    private const int Longest = 16 << 20;

    private readonly IOwnFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public SessionNote Read()
    {
        var path = Path.Combine(folder, FileName);
        var file = _files.Read(path, Longest) ?? throw new BuildNeededException("The last build left nothing for fast edits.");
        var note = JsonSerializer.Deserialize(file.Content.AsSpan(), SessionNoteJsonContext.Default.SessionNote) ?? throw new JsonException($"{path} is empty.");
        // The server starts only the program that it was given itself, so a new process would be of the same version as this one.
        if (note.Program != SessionNote.ThisProgram) throw new NoFastEditsException("The project uses another version of NetWasm now; restart dotnet watch to have fast edits again.");
        var mark = Path.Combine(folder, BuildMark.Name(note.Identity));
        var left = _files.Read(mark, 1) ?? throw new BuildNeededException("Another build started.");
        // The next build deletes both, and an edit looks for them before it is placed. The mark has a name of its own in each build, for
        // a file system whose clock takes long steps.
        return note with { Build = note.Build with { Folder = folder, Note = ImmutableDictionary<string, FileState>.Empty.Add(path, file.State).Add(mark, left.State) } };
    }
}
