// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Reads the program that the development mode reaches, whatever the compile's level is. An optimization can remove a throw no
// call reaches, or move it into its caller, so checking the optimized program would accept a program at one level and
// reject it at another, or name the wrong method.
internal sealed class BarebonesProgramChecker(
    IBarebonesEntryPointValidator entryPoints,
    ICompilationPreparationBuilder preparation,
    IProgramReachabilityBuilder reachability,
    IBarebonesSiteFinder sites,
    IBarebonesSiteFormatter formatter) : IBarebonesProgramChecker
{
    private readonly IBarebonesEntryPointValidator _entryPoints =
        entryPoints ?? throw new ArgumentNullException(nameof(entryPoints));
    private readonly ICompilationPreparationBuilder _preparation =
        preparation ?? throw new ArgumentNullException(nameof(preparation));
    private readonly IProgramReachabilityBuilder _reachability =
        reachability ?? throw new ArgumentNullException(nameof(reachability));
    private readonly IBarebonesSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IBarebonesSiteFormatter _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

    public void Check(CompilationRun run, ProgramMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!run.Options.Barebones)
            return;
        _entryPoints.Validate(metadata.Snapshot, run.Options);
        var options = run.Options with
        {
            Optimization = FinalWasmOptimization.O0,
            OptimizationOverrides = null,
            DiagnosticTracePath = null,
            DiagnosticLogPath = null,
        };
        var program = _reachability.Reach(metadata.Snapshot, _preparation.Prepare(metadata.Snapshot, options), null);
        var found = _sites.Find(program, options);
        if (found.IsEmpty)
            return;
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.BarebonesConstruct,
            "a barebones program has no exceptions, no heap and no runtime, and this one needs them at: " +
            string.Join("; ", _formatter.Format(found, metadata.Snapshot, metadata.Symbols, options))));
    }
}
