// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class EmittedUnitCommitter(
    IUnitKeptCompileInvalidator keptCompiles,
    IUnitStoreCommitter stores,
    IAnalysisStepRecorder steps,
    IKeptLayoutReader kept,
    IUnitlessAnswerAdder unitless,
    IPatchableInstanceReader instances,
    IUncompiledMethodSelector uncompiled,
    ITypeCaseReader typeCases,
    IPlannedTypeLister types,
    IUnitPlanSizePolicy sizes,
    IKeepObstacleReader obstacles) : IEmittedUnitCommitter
{
    private readonly IUnitKeptCompileInvalidator _keptCompiles = keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly IUnitStoreCommitter _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly IKeptLayoutReader _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly IUnitlessAnswerAdder _unitless = unitless ?? throw new ArgumentNullException(nameof(unitless));
    private readonly IPatchableInstanceReader _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly IUncompiledMethodSelector _uncompiled = uncompiled ?? throw new ArgumentNullException(nameof(uncompiled));
    private readonly ITypeCaseReader _typeCases = typeCases ?? throw new ArgumentNullException(nameof(typeCases));
    private readonly IPlannedTypeLister _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IUnitPlanSizePolicy _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));
    private readonly IKeepObstacleReader _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));

    public void Commit(CompiledUnitState? units, byte[] module, ManagedLayoutSnapshot layouts, ReachableProgram program, ProgramNumbers numbers,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (units is null) return;
        try
        {
            Keep(units, module, layouts, program, numbers, metadata);
        }
        catch (Exception exception) when (_obstacles.Read(exception) is { } obstacle)
        {
            units.KeepObstacle = obstacle;
        }
    }

    private void Keep(CompiledUnitState units, byte[] module, ManagedLayoutSnapshot layouts, ReachableProgram program, ProgramNumbers numbers,
        ProgramMetadataServices metadata)
    {
        if (units is { Directory: { } directory, Change: { } change })
        {
            // The compile kept has its answers in the units before these.
            _keptCompiles.Invalidate(directory);
            _steps.Record("emission unit commit", () => _stores.Commit(directory, change));
        }
        if (units is not { Change: { } published, FunctionIndices: { } functions, Target: { } target }) return;
        // A program that takes no edits is never kept running.
        var takesEdits = units.PatchableAssemblies.Count != 0;
        _steps.Record("emission plans", () => units.Kept = new UnitKeptCompile(module, functions, UnitPlanCodec.Encode(target, layouts, ProgramFacts(program) with
        {
            AllocatedTypes = _types.List(program.AllocatedTypes, metadata.TypeDefinitions),
            PatchableInstances = _instances.Read(program, units.PatchableAssemblies),
            RuntimeTypes = takesEdits ? _types.List(program.RuntimeTypes, metadata.TypeDefinitions) : [],
            CallableMethods = takesEdits
                ? [.. program.CallableMethods.OrderBy(static method => method.Key, StringComparer.Ordinal).Select(static method => UnitMethodInstanceCodec.Encode(method.Value))]
                : [],
            ReadMethods = takesEdits
                ? _uncompiled.Select(units.ReadMethods(), units.PatchableAssemblies,
                    program.Methods.Values.Concat(program.ConstructedMethods.Values).Select(static method => method.Method.Definition.Key).ToHashSet())
                : null,
            TypeCases = takesEdits ? _typeCases.Read(program.Methods.Values.Concat(program.ConstructedMethods.Values), program.DispatchCallSites, metadata) : [],
            VariantInterfaces = takesEdits
                ? _types.List(layouts.StaticData.VariantInterfaces, metadata.TypeDefinitions)
                : [],
            AskedAttributes = takesEdits
                ? _types.List(program.Methods.Values.Concat(program.ConstructedMethods.Values).SelectMany(static method => method.Facts.AskedAttributes).Distinct(),
                    metadata.TypeDefinitions)
                : [],
            AskedMembers = takesEdits
                ? [.. program.Methods.Values.Concat(program.ConstructedMethods.Values).SelectMany(static method => method.Facts.AskedMembers).Distinct()
                    .OrderBy(static member => member.Kind).ThenBy(static member => member.Name, StringComparer.Ordinal)]
                : [],
        }, units.AskedWithoutUnit is { } asked ? _unitless.Add(_kept.Read(layouts), asked) : UnitKeptLayouts.None, numbers, _sizes), [])
        {
            Compile = units.EmittedSegments.Compile,
            Analyzed = units.EmittedSegments.Compile,
            Units = published.Compile,
        });
    }

    // What a later compile's early cutoff derives an edited method's own facts from.
    private static UnitProgramFacts ProgramFacts(ReachableProgram program) => new(
        program.AllocatedTypes,
        program.Methods.ToDictionary(pair => pair.Key, pair => pair.Value.Method.CanonicalName),
        program.ConstructedMethods.Keys.ToHashSet(StringComparer.Ordinal),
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
