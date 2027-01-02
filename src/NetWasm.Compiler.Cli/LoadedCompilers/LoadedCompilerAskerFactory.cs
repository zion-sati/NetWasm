// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// A build and an edit differ in who says whether the answer is kept, which the caller asks.
internal sealed class LoadedCompilerAskerFactory(
    CompilerProgram program,
    ILoadedCompilerVersionReader versions,
    ITakeoverChecker takeovers,
    ILoadedCompilerNoteReader notes,
    IRunningProcessReader processes,
    IDevelopmentServerFinder servers,
    IEndReasonWriter reasons) : ILoadedCompilerAskerFactory
{
    private readonly CompilerProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly ILoadedCompilerVersionReader _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    private readonly ITakeoverChecker _takeovers = takeovers ?? throw new ArgumentNullException(nameof(takeovers));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly IDevelopmentServerFinder _servers = servers ?? throw new ArgumentNullException(nameof(servers));
    private readonly IEndReasonWriter _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));

    public ILoadedCompilerAsker Create(ILoadedCompilerCaller caller)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return new LostCompilerNoticer(new LoadedCompilerAsker(new RunningLoadedCompilerReader(_notes, _processes), _program, _versions, caller, _takeovers), _notes, _processes, _servers, _reasons);
    }
}
