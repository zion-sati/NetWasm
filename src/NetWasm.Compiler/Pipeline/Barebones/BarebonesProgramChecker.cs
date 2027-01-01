// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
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

    public BarebonesProgramFacts Check(CompilationRun run, ProgramMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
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
            return new(program.Program.Methods.Values.Concat(program.Program.ConstructedMethods.Values)
                .Any(static method => UsesExceptions(method.Body)));
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.BarebonesConstruct,
            "a barebones program has no runtime and allocates only with new; this one needs more at: " +
            string.Join("; ", _formatter.Format(found, metadata.Snapshot, metadata.Symbols, options))));
    }

    // A finally alone needs none: it is code that follows its try. Nor does the stop after a call that never returns.
    private static bool UsesExceptions(CilMethodBody body) =>
        body.ExceptionRegions.Any(static region => region.Kind != CilExceptionRegionKind.Finally) ||
        body.Instructions.Any(static instruction => instruction is { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns });
}
