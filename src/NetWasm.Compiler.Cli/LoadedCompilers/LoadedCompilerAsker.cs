// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LoadedCompilerAsker(ILoadedCompilerNoteReader running, CompilerProgram program, ILoadedCompilerVersionReader versions, ILoadedCompilerCaller caller, ITakeoverChecker takeovers) : ILoadedCompilerAsker
{
    // It may still write the files of the build before, for longer than ten seconds where the machine is busy and the program large. Without
    // it the edit takes as long, and so does the next one. And only edits that need little work are answered.
    private static readonly TimeSpan Accepts = TimeSpan.FromSeconds(30), Answers = TimeSpan.FromSeconds(30);

    private readonly ILoadedCompilerNoteReader _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly CompilerProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly ILoadedCompilerVersionReader _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    private readonly ILoadedCompilerCaller _caller = caller ?? throw new ArgumentNullException(nameof(caller));
    private readonly ITakeoverChecker _takeovers = takeovers ?? throw new ArgumentNullException(nameof(takeovers));

    public LoadedCompilerReply Ask(NwcArguments arguments, string notePath)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (_running.Read(notePath) is not { } loaded) return new(null, null);
        if (!LoadedCompilerOptions.MayServe(arguments)) return new(null, loaded);
        var answer = _caller.Call(loaded, LoadedCompilerOptions.RequestOf(arguments) with { Versions = _versions.Read(_program, arguments) }, Accepts, Answers);
        return new(answer?.Kind == LoadedCompilerAnswerKind.Accepted && _takeovers.IsTakenOver(loaded, notePath) ? new(LoadedCompilerAnswerKind.Replaced) : answer, loaded);
    }
}
