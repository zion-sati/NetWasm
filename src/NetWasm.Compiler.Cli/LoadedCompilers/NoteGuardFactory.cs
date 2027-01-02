// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// The project's files are a loaded compiler's while the project's file names it.
internal sealed class NoteGuardFactory(ILoadedCompilerNoteReader notes) : IProjectFilesGuardFactory
{
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));

    public IProjectFilesGuard Create(LoadedCompilerStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return new ProjectFilesGuard(new NoteGoneCondition(start.NotePath, start.Name, _notes));
    }
}
