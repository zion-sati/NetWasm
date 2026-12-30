// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedMethodPlacer(IAppendedByRefEffectsReader effects) : IAppendedMethodPlacer
{
    private readonly IAppendedByRefEffectsReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public CutoffFinding<KeptCompilation> Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only an edit of a hot-reload build adds a function (IMissingMethodFinder, IWrittenDispatchPlanner). One that adds none may write a
        // method again whose calls reach those of earlier edits.
        if (kept.Facts.PatchLedger is not { } ledger || written.Appended.IsEmpty && written.Dispatches.IsEmpty && ledger.Functions.IsEmpty && ledger.Dispatches.IsEmpty) return kept;
        var indices = ledger.Functions.ToDictionary(static function => function.Method, static function => function.Index);
        var dispatches = kept.Plans.Target.FunctionIndices.SharedVirtualDispatches.SetItems(ledger.Dispatches.Select(static dispatch =>
            KeyValuePair.Create(dispatch.Declaration, new WasmFunctionIndex(dispatch.Index))));
        var instances = written.Analyzed.Methods.Select(static method => method.Method).Where(static method => method.IsConstructed)
            .ToDictionary(static method => method.CanonicalName, StringComparer.Ordinal);
        var functions = written.Appended.Values.Where(method => !indices.ContainsKey(method)).Order()
            .Select((method, position) => new AppendedFunction(method, ledger.NextFunction + position,
                method.Constructed is { } name ? UnitMethodInstanceCodec.Encode(instances[name]).Encoding : null)).ToArray();
        var called = written.Dispatches.Select(static dispatch => dispatch.Declaration.CanonicalName).Where(name => !dispatches.ContainsKey(name))
            .Select((name, position) => new AppendedDispatch(name, ledger.NextFunction + functions.Length + position)).ToArray();
        var next = ledger.NextFunction + functions.Length + called.Length;
        if (next > ledger.EndFunction) return CutoffFinding<KeptCompilation>.Blocked("the room for the functions of edits is full");
        foreach (var function in functions) indices.Add(function.Method, function.Index);
        dispatches = dispatches.SetItems(called.Select(static dispatch => KeyValuePair.Create(dispatch.Declaration, new WasmFunctionIndex(dispatch.Index))));
        return kept with
        {
            AppendedFrom = ledger.NextFunction,
            Facts = kept.Facts with
            {
                SlottedFunctions = [.. kept.Facts.SlottedFunctions, .. Enumerable.Range(ledger.NextFunction, next - ledger.NextFunction)],
                PatchLedger = ledger with
                {
                    NextFunction = next,
                    Functions = [.. ledger.Functions, .. functions],
                    Dispatches = [.. ledger.Dispatches, .. called],
                },
            },
            Plans = Extended(kept.Plans, written, indices, dispatches, metadata),
            Functions = kept.Functions with
            {
                Functions = new ExtendedDictionary<string, int>(kept.Functions.Functions,
                    written.Appended.ToImmutableDictionary(static method => method.Key, method => indices[method.Value], StringComparer.Ordinal)),
            },
        };
    }

    private UnitPlans Extended(UnitPlans plans, WrittenMethods written, Dictionary<CompiledMethodKey, int> indices,
        ImmutableDictionary<string, WasmFunctionIndex> dispatches, ProgramMetadataServices metadata)
    {
        var program = plans.Program;
        var constructed = written.Appended.Where(static method => method.Value.Constructed is not null).ToArray();
        var direct = written.Appended.Except(constructed).ToImmutableDictionary(static method => method.Value.Definition, static method => method.Key);
        var functions = plans.Target.FunctionIndices;
        return plans with
        {
            Program = program with
            {
                DirectMethods = new ExtendedDictionary<EntityKey, string>(program.DirectMethods, direct),
                ConstructedMethods = constructed.Length == 0
                    ? program.ConstructedMethods
                    : program.ConstructedMethods.Concat(constructed.Select(static method => method.Key)).ToHashSet(StringComparer.Ordinal),
                ByRefEffects = new ExtendedDictionary<string, ManagedByRefMethodEffects>(program.ByRefEffects, _effects.Read(written, program, metadata)),
            },
            Target = plans.Target with
            {
                FunctionIndices = functions with
                {
                    // Those of earlier edits too: a dispatch function written again calls their overrides.
                    DirectMethods = functions.DirectMethods.SetItems(indices.Where(static method => method.Key.Constructed is null)
                        .Select(static method => KeyValuePair.Create(method.Key.Definition, new WasmFunctionIndex(method.Value)))),
                    ConstructedMethods = functions.ConstructedMethods.SetItems(indices.Where(static method => method.Key.Constructed is not null)
                        .Select(static method => KeyValuePair.Create(method.Key.Constructed!, new WasmFunctionIndex(method.Value)))),
                    SharedVirtualDispatches = dispatches,
                },
            },
        };
    }
}
