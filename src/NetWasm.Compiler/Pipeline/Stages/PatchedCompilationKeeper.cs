// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class PatchedCompilationKeeper(
    IKeptCompileWriter keptCompiles,
    ICompilationInputRecorder inputRecorder,
    ICompilerEmissionDiagnosticArtifactWriter emissionArtifacts) : IPatchedCompilationKeeper
{
    private readonly IKeptCompileWriter _keptCompiles =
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
        var carried = Carry(kept, facts);
        // The inputs first: a compile is kept once everything that belongs to it is.
        _inputRecorder.Record(inputs with { Report = inputs.Report + served.Account, StartsAgain = served.RestartReason is not null }, served.Suspensions);
        _keptCompiles.Write(inputs.Directory, () => facts.In(kept with { Module = patched, Compile = inputs.Compile, Carried = carried }));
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
            TypeSymbols = new(SymbolSidecarKind.Type, typeSymbols) { IsUnchanged = carried.TypeSymbols },
            // A sidecar is never empty (its header alone is 80 bytes); kept facts may read a missing one as empty.
            MethodSymbols = facts.MethodSymbols is { Length: > 0 } methodSymbols
                ? new(SymbolSidecarKind.Method, methodSymbols) { IsUnchanged = carried.MethodSymbols }
                : null,
            SlottedFunctions = facts.SlottedFunctions,
            PatchLedger = facts.PatchLedger,
            HotReloadId = facts.HotReloadId,
            PatchContent = served.Content,
            RestartReason = served.RestartReason,
            BaseChanges = facts.BaseChanges,
            Warnings = facts.Warnings,
            PatchedLastCompile = true,
        };
    }

    private static UnitCarriedFiles Carry(UnitKeptCompile kept, KeptCompilationFacts facts) =>
        new(kept.Compile, IsSame(kept.TypeSymbols, facts.TypeSymbols), IsSame(kept.MethodSymbols, facts.MethodSymbols));

    private static bool IsSame(byte[]? last, byte[]? now) => last is not null && now is not null && last.AsSpan().SequenceEqual(now);
}
