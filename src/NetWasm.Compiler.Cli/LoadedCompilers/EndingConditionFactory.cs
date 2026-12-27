// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class EndingConditionFactory(IProjectFolderChecker folders, ILoadedCompilerNoteReader notes, IRunningProcessReader processes, IMachineMemoryReader memory, TimeProvider clock) :
    IEndingConditionFactory
{
    private static readonly TimeSpan Idle = TimeSpan.FromMinutes(15);

    private readonly IProjectFolderChecker _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly IMachineMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public ImmutableArray<IEndingCondition> Create(LoadedCompilerStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return
        [
            new ProjectMovedCondition(start.Program.WorkingFolder, _folders),
            new NoteGoneCondition(start.NotePath, start.Name, _notes),
            new ServerGoneCondition(start.ServerPath, _processes, _clock),
            new IdleCondition(Idle, _clock),
            new MemoryShortCondition(_memory),
        ];
    }
}
