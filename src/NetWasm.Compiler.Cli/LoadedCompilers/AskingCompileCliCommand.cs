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
    ILoadedCompilerNoteReader running,
    ILoadedCompilerVersionReader versions,
    ILoadedCompilerCaller caller,
    ILoadedCompilerEnder ender,
    ILoadedCompilerStarter starter,
    IConsole console) : ICompilerCliCommand
{
    // It may still write the files of the build before; and only edits that need little work are answered.
    private static readonly TimeSpan Accepts = TimeSpan.FromSeconds(10), Answers = TimeSpan.FromSeconds(30);

    private readonly ICompilerCliCommand _compile = compile ?? throw new ArgumentNullException(nameof(compile));
    private readonly ILoadedCompilerNoteReader _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly ILoadedCompilerVersionReader _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    private readonly ILoadedCompilerCaller _caller = caller ?? throw new ArgumentNullException(nameof(caller));
    private readonly ILoadedCompilerEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly ILoadedCompilerStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public string Name => _compile.Name;

    public FrozenSet<string> Options => _compile.Options;

    public int Run(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var options = new NwcOptionValues(arguments);
        if (options.Single(LoadedCompilerOptions.Note) is not { } note) return _compile.Run(arguments);
        var server = options.Single(LoadedCompilerOptions.Server) ??
            throw CliOptionException.Create($"-{LoadedCompilerOptions.Note} needs -{LoadedCompilerOptions.Server}");
        // One that runs is ended, since this nwc writes the files itself.
        var mayServe = LoadedCompilerOptions.MayServe(arguments);
        var answer = mayServe && _running.Read(note) is { } loaded
            ? _caller.Call(loaded, new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile)
            {
                Versions = _versions.Read(arguments),
                WholeModule = !options.Toggle(LoadedCompilerOptions.LoadPatch),
                Edit = options.Single(LoadedCompilerOptions.Edit),
            }, Accepts, Answers)
            : null;
        if (answer?.Kind == LoadedCompilerAnswerKind.Compiled)
        {
            foreach (var line in answer.Lines) _console.WriteLine(line);
            return 0;
        }
        // It stays for the next edit, and writes nothing meanwhile.
        if (answer?.Kind == LoadedCompilerAnswerKind.NotServed) return _compile.Run(arguments);
        if (_ender.End(note) is { } stuck)
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.HostFailure,
                $"process {stuck.Id}, the project's loaded compiler, does not end; end it, as two compilers must not write the same files"));
        var exitCode = _compile.Run(arguments);
        if (exitCode == 0 && mayServe) _starter.Start(arguments, note, server);
        return exitCode;
    }
}
