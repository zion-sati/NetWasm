// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class EmittedUnitCommitter(
    IUnitStoreCommitter stores,
    IAnalysisStepRecorder steps) : IEmittedUnitCommitter
{
    private readonly IUnitStoreCommitter _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public void Commit(CompiledUnitState? units, byte[] module, ManagedLayoutSnapshot layouts, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (units is { Directory: { } directory, Change: { } change })
            _steps.Record("emission unit commit", () => _stores.Commit(directory, change));
        if (units is { FunctionIndices: { } functions, Target: { } target })
            units.Kept = new UnitKeptCompile(module, functions, UnitPlanCodec.Encode(target, layouts, ProgramFacts(program)), []);
    }

    // What a later compile's early cutoff derives an edited method's own facts from.
    private static UnitProgramFacts ProgramFacts(ReachableProgram program) => new(
        program.AllocatedTypes,
        program.Methods.ToDictionary(pair => pair.Key, pair => pair.Value.Method.CanonicalName),
        [.. program.ConstructedMethods.Keys.Order(StringComparer.Ordinal)],
        program.ManagedByRefEffects.Methods
            .Where(pair => !pair.Value.WrittenArguments.IsEmpty || !pair.Value.EscapedArguments.IsEmpty ||
                !pair.Value.ReturnedArgumentAliases.IsEmpty)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
        program.ManagedByRefEffects.Callees,
        program.FieldWrites is { } writes
            ? new UnitFieldWrites(writes.Written, writes.Instances.Everywhere, writes.Instances.SomeInstantiation,
                writes.Instances.Instantiations)
            : null)
    {
        EvaluatedMethods = program.EvaluatedMethods,
    };
}
