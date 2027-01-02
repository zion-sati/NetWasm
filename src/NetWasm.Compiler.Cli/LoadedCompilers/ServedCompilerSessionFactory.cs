// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Makes nwc's compiler with these differences: it stops where a full compile would start, asks the guard before each file it
/// keeps, leaves those until the answer is given, and finds the last compile in memory where it is held.
/// </summary>
internal sealed class ServedCompilerSessionFactory(IConsole console, IProjectFilesGuard guard, ServedCompile compile) : INwcCompilerSessionFactory
{
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));
    private readonly ServedCompile _compile = compile ?? throw new ArgumentNullException(nameof(compile));

    public INwcCompilerSession Create(ExternalToolCommand? wasmTools)
    {
        // An edit that fails or is dropped leaves those of the compile before it.
        var assemblies = new HeldAssemblies();
        var services = new ServiceCollection().AddServedEdits(_guard).AddWorkAfterAnswer(_compile.Work)
            .AddHeldInputs(_compile.Slot, assemblies).AddHeldAssemblies(_compile.Slot.Assemblies, assemblies);
        if (_compile.Held is { } held) services.AddHeldCompile(held, _compile.Slot);
        // Warnings stay, and so does the line that says why the app starts again.
        if (!_compile.ReportsProgress) services.AddLogging(static logging => logging.AddFilter<NwcConsoleLoggerProvider>(NwcConsoleLoggerProvider.ProgressCategory, LogLevel.Warning));
        return NwcCompilerComposition.CreateSession(services, _console, wasmTools, CachingWasmToolsFactory.DefaultDirectory());
    }
}
