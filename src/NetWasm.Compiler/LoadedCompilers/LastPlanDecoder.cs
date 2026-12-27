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

internal sealed class LastPlanDecoder(
    IKeptDefinitionSelector definitions,
    IProgramMetadataOpener metadata,
    ICompilationInputDetector changes,
    IMethodRepositoryFactory methods,
    IFieldRepositoryFactory fields,
    IKeptPlanReader plans) : ILastPlanReader
{
    private readonly IKeptDefinitionSelector _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IProgramMetadataOpener _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly ICompilationInputDetector _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepositoryFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IKeptPlanReader _plans = plans ?? throw new ArgumentNullException(nameof(plans));

    // Plans name methods by the definitions they are read with, so those must be the last compile's.
    public HeldPlans? Read(CompilerOptions options, LastCompilationInputs last, UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(kept);
        using var lease = _metadata.Open(options, _definitions.Select(options, last));
        var inputs = _changes.Detect(options, lease.Snapshot, last);
        return inputs.Changes.Removed == 0 && inputs.Changes.Assemblies.All(static assembly => assembly.Change == AssemblyInputChange.Unchanged) &&
            _plans.Read(kept, inputs, _methods.Create(lease.Snapshot), _fields.Create(lease.Snapshot)) is { } plans
            ? new(kept.Compile, plans)
            : null;
    }
}
