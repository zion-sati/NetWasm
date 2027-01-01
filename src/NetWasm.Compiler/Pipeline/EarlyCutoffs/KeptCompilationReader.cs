// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptCompilationReader(IUnitKeptCompileLoader keptCompiles,
    ICompilationOptionsFingerprinter optionFingerprints, IKeptFunctionIndexReader functionIndices, IKeptPlanReader plans,
    IKeptUnitStoreOpener units, IRemainingDefinitionsFactory remaining, IAppendedTypeJoiner types, IMadeTypeJoiner made, IEnumListJoiner enums, IAppendedInitializerJoiner initializers, IAppendedDelegateJoiner delegates) : IKeptCompilationReader
{
    private readonly IUnitKeptCompileLoader _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationOptionsFingerprinter _optionFingerprints =
        optionFingerprints ?? throw new ArgumentNullException(nameof(optionFingerprints));
    private readonly IKeptFunctionIndexReader _functionIndices =
        functionIndices ?? throw new ArgumentNullException(nameof(functionIndices));
    private readonly IKeptPlanReader _plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IKeptUnitStoreOpener _units = units ?? throw new ArgumentNullException(nameof(units));
    private readonly IRemainingDefinitionsFactory _remaining = remaining ?? throw new ArgumentNullException(nameof(remaining));
    private readonly IAppendedTypeJoiner _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMadeTypeJoiner _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IEnumListJoiner _enums = enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IAppendedInitializerJoiner _initializers = initializers ?? throw new ArgumentNullException(nameof(initializers));
    private readonly IAppendedDelegateJoiner _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));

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
        var removed = request.Inputs.Changes.Assemblies.SelectMany(static assembly => assembly.Removed.Select(definition =>
            (Assembly: new AssemblyIdentity(assembly.Name), Definition: definition)))
            .Where(removed => !request.Metadata.RemainingTypes.Contains(new(removed.Assembly, removed.Definition.Owner)))
            .ToDictionary(static removed => new EntityKey(removed.Assembly, removed.Definition.Token), static removed => removed.Definition);
        if (removed.Count != 0) (methods, fields) = _remaining.Create(methods, fields, removed);
        if (_plans.Read(kept, request.Inputs, methods, fields) is not { } compiled) return Blocked("the last compile's plans cannot be replayed");
        // Plans that were read for an earlier edit are not read again.
        if (removed.FirstOrDefault(definition => compiled.NamedDefinitions.Contains(definition.Key)).Value is { } gone) throw new RemovedDefinitionException(gone);
        var plans = _delegates.Join(_initializers.Join(_enums.Join(_made.Join(_types.Join(compiled, facts.PatchLedger?.Types ?? []),
            [.. facts.PatchLedger?.MadeTypes.Select(static type => type.Identity) ?? []]), facts.PatchLedger?.Enums), facts.PatchLedger?.Initializers ?? []),
            facts.PatchLedger?.Delegates ?? []);
        return new KeptCompilation(kept, facts, plans, Units(request.Inputs.Directory, kept.Units, plans.Layouts, methods, fields), functions);
    }

    private KeptUnits Units(string directory, Guid compile, UnitKeptLayouts layouts, IMethodRepository methods, IFieldRepository fields)
    {
        var store = new Lazy<UnitStore>(() => _units.Open(directory, compile));
        return new(store, new(() => UnitAnswers.Over(store.Value, methods, fields, layouts)));
    }

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
