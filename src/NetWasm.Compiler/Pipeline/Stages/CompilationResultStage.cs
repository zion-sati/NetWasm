// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationResultStage(
    ICompilationSymbolSidecarBinder symbolSidecars,
    ISlottedFunctionSelector slottedFunctions,
    IPatchLedgerOpener patchLedgers,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationResultStage
{
    private readonly ICompilationSymbolSidecarBinder _symbolSidecars =
        symbolSidecars ?? throw new ArgumentNullException(nameof(symbolSidecars));
    private readonly ISlottedFunctionSelector _slottedFunctions =
        slottedFunctions ?? throw new ArgumentNullException(nameof(slottedFunctions));
    private readonly IPatchLedgerOpener _patchLedgers =
        patchLedgers ?? throw new ArgumentNullException(nameof(patchLedgers));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public CompilationResult Project(CompilationRun run, ReachableProgram program, CompilationLayouts layouts, EmittedCompilation emitted,
        HostInteropManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(emitted);
        _stages.Start(run, "result projection and binding", CompilerMetricStage.ResultProjectionAndBinding);
        var emission = emitted.Emission;
        var result = _symbolSidecars.Bind(
            new CompilationResult(emitted.ApplicationModule, program, layouts.Snapshot, manifest, emission.Result.StaticDataEnd)
            {
                FunctionImports = emission.Result.FunctionImports,
                NativeImports = emission.Result.NativeImports,
                RuntimeFeatures = emission.Result.RuntimeFeatures,
                NativeCallbackSupport = emission.Result.NativeCallbackSupport,
                Pieces = emitted.Pieces,
                SlottedFunctions = [.. _slottedFunctions.Select(run.Options, program, emission.Intrinsics, emission.Result.FunctionIndices, emission.Result.Parts)
                    .Union(emission.Placement.SlottedFunctions).Order()],
                PatchLedger = _patchLedgers.Open(run.Options, layouts.Snapshot.StringTypeId, emission.Numbers, emission.Placement.StaticConstructors),
                PatchContent = emission.Placement.Content,
                BaseChanges = emission.Placement.BaseChanges,
            },
            emission.TypeSymbols,
            emission.Result.BuildId,
            emission.Result.StackTraceSymbols,
            emission.ReadsTypeNames,
            run.Options.EmitStackTrace);
        _counter.Count(run, "functionImports", result.FunctionImports.Length);
        _counter.Count(run, "runtimeFeatures", result.RuntimeFeatures.Length);
        return result;
    }
}
