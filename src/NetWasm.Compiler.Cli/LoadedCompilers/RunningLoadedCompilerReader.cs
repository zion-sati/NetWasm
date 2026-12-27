// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// Only a loaded compiler that runs: nobody has to wait for one that does not.
internal sealed class RunningLoadedCompilerReader(ILoadedCompilerNoteReader notes, IRunningProcessReader processes) : ILoadedCompilerNoteReader
{
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public LoadedCompilerNote? Read(string path) =>
        _notes.Read(path) is { } note && _processes.Read(note.Process.Id)?.IsCertainly(note.Process) == true ? note : null;
}
