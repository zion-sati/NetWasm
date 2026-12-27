// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Makes nwc's compiler with these differences: it stops where a full compile would start, asks the guard before each file it
/// keeps, leaves those until the answer is given, and finds the last compile in memory where it is held.
/// </summary>
internal sealed class ServedCompilerSessionFactory(IConsole console, ServedCompile compile) : INwcCompilerSessionFactory
{
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));
    private readonly ServedCompile _compile = compile ?? throw new ArgumentNullException(nameof(compile));

    public INwcCompilerSession Create(ExternalToolCommand? wasmTools)
    {
        var services = new ServiceCollection().AddServedEdits(_compile.Guard).AddHeldInputs(_compile.Inputs).AddWorkAfterAnswer(_compile.Work);
        if (_compile.Held is { } held) services.AddHeldCompile(held);
        return NwcCompilerComposition.CreateSession(services, _console, wasmTools, CachingWasmToolsFactory.DefaultDirectory());
    }
}
