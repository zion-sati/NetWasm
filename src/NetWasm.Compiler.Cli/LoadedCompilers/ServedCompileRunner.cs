// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ServedCompileRunner(IHeldCompileTaker held, HeldInputs inputs, WorkAfterAnswer work,
    Func<string[], IConsole, ServedCompile, int> compile) : IServedCompileRunner
{
    private readonly IHeldCompileTaker _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly HeldInputs _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly Func<string[], IConsole, ServedCompile, int> _compile = compile ?? throw new ArgumentNullException(nameof(compile));

    public ImmutableArray<string>? Run(ImmutableArray<string> arguments, LoadedCompilerRequest request, IProjectFilesGuard guard)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(guard);
        var console = new LineKeepingConsole();
        try
        {
            var exitCode = _compile(["-nologo", .. arguments, .. LoadedCompilerOptions.OfTheRequest(request)], console, new(guard, _held.Take(), _inputs, _work));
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
