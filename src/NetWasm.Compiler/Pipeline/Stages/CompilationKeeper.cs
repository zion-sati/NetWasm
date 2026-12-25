// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationKeeper(
    ICompilationInputRecorder inputRecorder,
    IUnitKeptCompileCommitter keptCompiles,
    ICompilationOptionsFingerprinter optionFingerprints) : ICompilationKeeper
{
    private readonly ICompilationInputRecorder _inputRecorder =
        inputRecorder ?? throw new ArgumentNullException(nameof(inputRecorder));
    private readonly IUnitKeptCompileCommitter _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationOptionsFingerprinter _optionFingerprints =
        optionFingerprints ?? throw new ArgumentNullException(nameof(optionFingerprints));

    public void Keep(CompilerOptions options, CompilationInputObservation? inputs, EarlyCutoffEmission? cutoff, CompiledUnitState? units,
        ReachableProgram program, ModuleCompilationResult module, RuntimeTypeSymbolTable typeSymbols)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(typeSymbols);
        _inputRecorder.Record(inputs is null ? null : inputs with
        {
            Report = inputs.Report + cutoff?.Account,
            StartsAgain = module.RestartReason is not null,
        }, program);
        // The compile is kept for the next to patch once its facts are known.
        if (units is not { Directory: { } directory, Kept: { } kept })
            return;
        _keptCompiles.Commit(directory, kept with
        {
            Facts = KeptCompilationFacts.Write(
                KeptCompilationFacts.Of(_optionFingerprints.Fingerprint(options), module) with { TypeSymbolsDigest = [.. typeSymbols.Digest] }),
        });
    }
}
