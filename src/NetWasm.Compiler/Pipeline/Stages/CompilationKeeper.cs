// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationKeeper(
    ICompilationInputRecorder inputRecorder,
    IKeptCompileWriter keptCompiles,
    IKeptCompileDropper dropper,
    ICompilationOptionsFingerprinter optionFingerprints,
    IJSHostModuleImportFinder moduleImports,
    IKeptProgramRecorder programs) : ICompilationKeeper
{
    private readonly ICompilationInputRecorder _inputRecorder =
        inputRecorder ?? throw new ArgumentNullException(nameof(inputRecorder));
    private readonly IKeptCompileWriter _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly IKeptCompileDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));
    private readonly ICompilationOptionsFingerprinter _optionFingerprints =
        optionFingerprints ?? throw new ArgumentNullException(nameof(optionFingerprints));
    private readonly IJSHostModuleImportFinder _moduleImports = moduleImports ?? throw new ArgumentNullException(nameof(moduleImports));
    private readonly IKeptProgramRecorder _programs = programs ?? throw new ArgumentNullException(nameof(programs));

    public void Keep(CompilerOptions options, CompilationInputObservation? inputs, EarlyCutoffEmission? cutoff, CompiledUnitState? units,
        ReachableProgram program, ModuleCompilationResult module, CompilationEmission emission)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(emission);
        _inputRecorder.Record(inputs is null ? null : inputs with
        {
            Report = inputs.Report + cutoff?.Account,
            StartsAgain = module.RestartReason is not null,
            IsDeclined = cutoff is { Module: null },
        }, program);
        // The compile is kept for the next to patch once its facts are known.
        if (units is not { Directory: { } directory }) return;
        if (units.KeepObstacle is { } obstacle) _dropper.Drop(directory, obstacle);
        if (units.Kept is not { } kept) return;
        _keptCompiles.Write(directory, () =>
            (KeptCompilationFacts.Of(_optionFingerprints.Fingerprint(options), module) with
            {
                TypeSymbolsDigest = [.. emission.TypeSymbols.Digest],
                ModuleNamingMethods = module.InteropManifest.ModuleImports.IsEmpty ? [] : _moduleImports.Find(program).NamedByCallsOf,
            }).In(kept) with
            { Program = _programs.Record(options, program, emission.Intrinsics) });
    }
}
