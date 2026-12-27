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
    IConsole console) : ICompilerCliCommand
{
    private readonly ICompilerCliCommand _compile = compile ?? throw new ArgumentNullException(nameof(compile));
    private readonly ILoadedCompilerAsker _asker = asker ?? throw new ArgumentNullException(nameof(asker));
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
        var server = LoadedCompilerOptions.ServerOf(options);
        // One that runs is ended, since this nwc writes the files itself.
        var mayServe = LoadedCompilerOptions.MayServe(arguments);
        var answer = mayServe ? _asker.Ask(arguments, note) : null;
        if (answer?.Kind == LoadedCompilerAnswerKind.Compiled)
        {
            foreach (var line in answer.Lines) _console.WriteLine(line);
            return 0;
        }
        if (answer?.Kind == LoadedCompilerAnswerKind.Replaced)
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.HostFailure, "another build of this project took over, or its obj folder was cleaned; build again"));
        // It stays for the next edit, and writes nothing meanwhile.
        if (answer?.Kind == LoadedCompilerAnswerKind.NotServed) return _compile.Run(arguments);
        if (_ender.End(note, process => _console.WriteLine($"NetWasm: Waiting for process {process.Id}, which compiles this project for dotnet watch, to end...")) is { } reason)
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.HostFailure, reason));
        var exitCode = _compile.Run(arguments);
        if (exitCode == 0 && mayServe) _starter.Start(arguments, note, server);
        return exitCode;
    }
}
