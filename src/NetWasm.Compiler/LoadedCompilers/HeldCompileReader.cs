// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldCompileReader(
    ILastCompilationInputReader inputs,
    IUnitKeptCompileLoader keptCompiles,
    IKeptFunctionIndexReader functions,
    IKeptDefinitionSelector definitions,
    IProgramMetadataOpener metadata,
    ICompilationInputDetector changes,
    IMethodRepositoryFactory methods,
    IFieldRepositoryFactory fields,
    IKeptPlanReader plans) : IHeldCompileReader
{
    private readonly ILastCompilationInputReader _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly IUnitKeptCompileLoader _keptCompiles = keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly IKeptFunctionIndexReader _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly IKeptDefinitionSelector _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IProgramMetadataOpener _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly ICompilationInputDetector _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepositoryFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IKeptPlanReader _plans = plans ?? throw new ArgumentNullException(nameof(plans));

    public HeldCompile? Read(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (_inputs.Read(options) is not { } last || _keptCompiles.Load(last.Directory) is not { } kept || kept.Compile != last.Compile) return null;
        // The plans' bytes are let go once they are decoded.
        return new(last, kept with { Plans = [] }, _functions.Read(kept)) { Plans = Plans(options, last, kept) };
    }

    // Plans name methods by the definitions they are read with, so those must be the last compile's.
    private UnitPlans? Plans(CompilerOptions options, LastCompilationInputs last, UnitKeptCompile kept)
    {
        using var lease = _metadata.Open(options, _definitions.Select(options, last));
        var inputs = _changes.Detect(options, lease.Snapshot, last);
        return inputs.Changes.Removed == 0 && inputs.Changes.Assemblies.All(static assembly => assembly.Change == AssemblyInputChange.Unchanged)
            ? _plans.Read(kept, inputs, _methods.Create(lease.Snapshot), _fields.Create(lease.Snapshot))
            : null;
    }
}
