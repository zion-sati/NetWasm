// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ServedCompileRunner(ILoadedCompilerNoteReader notes, IHeldCompileTaker held, WorkAfterAnswer work,
    Func<string[], IConsole, ServedCompile, int> compile) : IServedCompileRunner
{
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IHeldCompileTaker _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly Func<string[], IConsole, ServedCompile, int> _compile = compile ?? throw new ArgumentNullException(nameof(compile));

    public ImmutableArray<string>? Run(LoadedCompilerStart start, LoadedCompilerRequest request)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(request);
        var console = new LineKeepingConsole();
        try
        {
            var exitCode = _compile(["-nologo", .. start.Arguments, .. LoadedCompilerOptions.OfTheRequest(request)], console,
                new(new ProjectFilesGuard(new NoteGoneCondition(start.NotePath, start.Name, _notes)), _held.Take(), _work));
            if (exitCode == 0) return [.. console.Lines];
        }
        // The asking nwc finds the same error and shows it.
        catch (Exception exception) when (exception is CompilerException or FullCompileNeededException)
        {
        }
        // The asking nwc writes the files now, and nothing of this compile comes after them.
        _work.Steps.Clear();
        return null;
    }
}
