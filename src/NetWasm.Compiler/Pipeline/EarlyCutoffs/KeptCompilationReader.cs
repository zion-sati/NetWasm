// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptCompilationReader(IUnitKeptCompileLoader keptCompiles,
    ICompilationOptionsFingerprinter optionFingerprints, IKeptFunctionIndexReader functionIndices, IKeptPlanReader plans,
    IKeptUnitStoreOpener units) : IKeptCompilationReader
{
    private readonly IUnitKeptCompileLoader _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationOptionsFingerprinter _optionFingerprints =
        optionFingerprints ?? throw new ArgumentNullException(nameof(optionFingerprints));
    private readonly IKeptFunctionIndexReader _functionIndices =
        functionIndices ?? throw new ArgumentNullException(nameof(functionIndices));
    private readonly IKeptPlanReader _plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IKeptUnitStoreOpener _units = units ?? throw new ArgumentNullException(nameof(units));

    public CutoffFinding<KeptCompilation> Read(EarlyCutoffRequest request, IMethodRepository methods, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(fields);
        if (_keptCompiles.Load(request.Inputs.Directory) is not { } kept) return Blocked("no compile was kept");
        // Another compile kept its files since these inputs were read, or the disk kept those of two.
        if (kept.Compile != request.Inputs.LastCompile) return Blocked("the inputs are not those of the compile that was kept");
        if (KeptCompilationFacts.Read(kept) is not { } facts) return Blocked("the last compile kept no facts");
        if (facts.Options != _optionFingerprints.Fingerprint(request.Options))
            return Blocked("the last compile ran with other options");
        if (facts.EntryPointToken != request.Preparation.Entry.EntryPoint?.Key.MetadataToken)
            return Blocked("the program has another entry point");
        var functions = _functionIndices.Read(kept);
        if (functions.Functions.Count == 0) return Blocked("the last compile kept no function indices");
        return _plans.Read(kept, request.Inputs, methods, fields) is { } plans
            ? new KeptCompilation(kept, facts, plans, Units(request.Inputs.Directory, kept.Units, plans.Layouts, methods, fields), functions)
            : Blocked("the last compile's plans cannot be replayed");
    }

    private KeptUnits Units(string directory, Guid compile, UnitKeptLayouts layouts, IMethodRepository methods, IFieldRepository fields)
    {
        var store = new Lazy<UnitStore>(() => _units.Open(directory, compile));
        return new(store, new(() => UnitAnswers.Over(store.Value, methods, fields, layouts)));
    }

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
