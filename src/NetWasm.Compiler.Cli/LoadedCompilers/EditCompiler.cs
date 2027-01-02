// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Lets the project's loaded compiler do an edit that no build has made. Where none answers it does the same itself, slower,
/// and starts one for the next edit.
/// </summary>
internal sealed class EditCompiler(
    ILoadedCompilerAsker asker,
    ILoadedCompilerEnder ender,
    IServedCompileRunner compiles,
    WorkAfterAnswer work,
    IEditVerdict verdict,
    ILoadedCompilerStarter starter) : IEditCompiler
{
    private readonly ILoadedCompilerAsker _asker = asker ?? throw new ArgumentNullException(nameof(asker));
    private readonly ILoadedCompilerEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly IServedCompileRunner _compiles = compiles ?? throw new ArgumentNullException(nameof(compiles));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly IEditVerdict _verdict = verdict ?? throw new ArgumentNullException(nameof(verdict));
    private readonly ILoadedCompilerStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));

    public bool Compile(NwcArguments arguments, string notePath, string serverPath, IProjectFilesGuard guard)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(guard);
        switch (_asker.Ask(arguments, notePath).Answer?.Kind)
        {
            case LoadedCompilerAnswerKind.Compiled:
                return true;
            case LoadedCompilerAnswerKind.Dropped or LoadedCompilerAnswerKind.NotServed or LoadedCompilerAnswerKind.Replaced:
                return false;
        }
        // Two compilers must not write the same files. The build that comes now says why, as nobody reads more than the answer here.
        if (_ender.End(notePath, static _ => { }) is not null) return false;
        if (_compiles.Run(LoadedCompilerOptions.CommandLineOfTheCompile(arguments), LoadedCompilerOptions.RequestOf(arguments), guard) is not { } lines) return false;
        if (!_verdict.Keeps(new(LoadedCompilerAnswerKind.Compiled) { Lines = lines })) return false;
        while (_work.Steps.TryDequeue(out var step)) step();
        _starter.Start(arguments, notePath, serverPath);
        return true;
    }
}
