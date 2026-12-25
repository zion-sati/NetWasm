// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class PatchedCompilationKeeper(
    IUnitKeptCompileCommitter keptCompiles,
    ICompilationInputRecorder inputRecorder,
    ICompilerEmissionDiagnosticArtifactWriter emissionArtifacts) : IPatchedCompilationKeeper
{
    private readonly IUnitKeptCompileCommitter _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationInputRecorder _inputRecorder =
        inputRecorder ?? throw new ArgumentNullException(nameof(inputRecorder));
    private readonly ICompilerEmissionDiagnosticArtifactWriter _emissionArtifacts =
        emissionArtifacts ?? throw new ArgumentNullException(nameof(emissionArtifacts));

    public ModuleCompilationResult? Keep(CompilerOptions options, MetadataCompilationSnapshot metadata, CompilationInputObservation inputs, EarlyCutoffEmission served)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(inputs);
        // The patched module names its types and methods as the last compile did, or as its sources name its methods'
        // lines now, with the sidecars and build ID the cutoff took again over them (its facts).
        if (served is not { Module: { } patched, Kept: { } kept, Facts: { TypeSymbols: { } typeSymbols } facts })
            return null;
        _keptCompiles.Commit(inputs.Directory, kept with { Module = patched, Facts = KeptCompilationFacts.Write(facts) });
        _inputRecorder.Record(inputs with { Report = inputs.Report + served.Account });
        _emissionArtifacts.WriteEmission(options, patched);
        return new ModuleCompilationResult(patched, facts.InteropManifest, facts.StaticDataEnd)
        {
            FunctionImports = facts.FunctionImports,
            NativeImports = facts.NativeImports,
            NativeCallbackSupport = facts.NativeCallbackSupport,
            RuntimeFeatures = facts.RuntimeFeatures,
            // Its row in the image the build has now.
            EntryPointToken = facts.EntryPointToken is { } entry ? metadata.EntryAssemblyTokens.InImage(entry) : null,
            SynchronousEntry = facts.SynchronousEntry,
            TypeSymbols = new(SymbolSidecarKind.Type, typeSymbols),
            // A sidecar is never empty (its header alone is 80 bytes); kept facts may read a missing one as empty.
            MethodSymbols = facts.MethodSymbols is { Length: > 0 } methodSymbols
                ? new(SymbolSidecarKind.Method, methodSymbols)
                : null,
            SlottedFunctions = facts.SlottedFunctions,
            PatchLedger = facts.PatchLedger,
            PatchContent = served.Content,
            PatchedLastCompile = true,
        };
    }
}
