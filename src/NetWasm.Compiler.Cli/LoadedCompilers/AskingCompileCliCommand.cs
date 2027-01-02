// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Lets the project's loaded compiler do the compile, where a build names the file of one, and compiles itself where there is
/// none or it does not serve the edit. Then it starts one for the next build.
/// </summary>
internal sealed class AskingCompileCliCommand(
    ICompilerCliCommand compile,
    ILoadedCompilerAsker asker,
    ILoadedCompilerEnder ender,
    ILoadedCompilerStarter starter,
    IProjectTaker projects,
    IConsole console) : ICompilerCliCommand
{
    private readonly ICompilerCliCommand _compile = compile ?? throw new ArgumentNullException(nameof(compile));
    private readonly ILoadedCompilerAsker _asker = asker ?? throw new ArgumentNullException(nameof(asker));
    private readonly ILoadedCompilerEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly ILoadedCompilerStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IProjectTaker _projects = projects ?? throw new ArgumentNullException(nameof(projects));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public string Name => _compile.Name;

    public FrozenSet<string> Options => _compile.Options;

    public int Run(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Single(LoadedCompilerOptions.Note) is not { } note)
            return arguments.Single(LoadedCompilerOptions.Ended) is { } ended ? CompileAfter(ended, arguments) : _compile.Run(arguments);
        var server = LoadedCompilerOptions.ServerOf(arguments);
        var (answer, asked) = _asker.Ask(arguments, note);
        if (answer?.Kind == LoadedCompilerAnswerKind.Compiled)
        {
            foreach (var line in answer.Lines) _console.WriteLine(line);
            return 0;
        }
        if (answer?.Kind == LoadedCompilerAnswerKind.Replaced)
            throw ProjectTaker.Error(ProjectTaker.TakenOver);
        // It stays for the next edit, and writes nothing meanwhile.
        if (answer?.Kind == LoadedCompilerAnswerKind.NotServed) return _compile.Run(arguments);
        // Until everything is written and the next one is started.
        using var alone = asked is null ? null : _projects.Take(asked, answer?.Kind == LoadedCompilerAnswerKind.Accepted, note);
        var exitCode = CompileWithout(note, arguments);
        if (exitCode == 0 && LoadedCompilerOptions.MayServe(arguments)) _starter.Start(arguments, note, server);
        return exitCode;
    }

    // An nwc that still waited for the one that was ended compiles now too. It may be the first, and leave another one loaded.
    private int CompileAfter(string ended, NwcArguments arguments)
    {
        using var alone = _projects.Take(null, tookRequest: false, ended);
        return CompileWithout(ended, arguments);
    }

    // One that runs is ended, since this nwc writes the files itself.
    private int CompileWithout(string note, NwcArguments arguments) =>
        _ender.End(note, process => _console.WriteLine($"NetWasm: Waiting for process {process.Id}, which compiles this project for dotnet watch, to end...")) is { } reason
            ? throw ProjectTaker.Error(reason)
            : _compile.Run(arguments);
}
