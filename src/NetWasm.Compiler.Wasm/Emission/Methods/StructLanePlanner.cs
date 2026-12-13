// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The struct locals a method keeps in Wasm locals (lanes) instead of its value frame: the local a return of results
// returns (ReturnBufferLocals.FindLanes), the locals calls store their results in (CallResultLanes) and the temporaries
// built field by field for a call that takes them by their fields (ArgumentLanes); and the call results stored whole
// from their lanes (CallResultStores).
internal sealed record StructLanePlan(ReturnLanePlan? Return, CallResultLanePlan CallResults, ArgumentLanePlan Arguments)
{
    public static StructLanePlan Empty { get; } = new(null, CallResultLanePlan.Empty, ArgumentLanePlan.Empty);

    // Every local in lanes.
    public ImmutableHashSet<int> Locals { get; } =
        CallResults.Locals.Union(Arguments.Locals.Keys).Union(Return?.Locals ?? []);
}

internal interface IStructLanePlanner
{
    // promotedLocals: the locals the aggregate value plan keeps in lanes of its own; projectedStores: the stores an
    // aggregate promotion's projection or a scalar-replaced aggregate's access emits.
    StructLanePlan Plan(StructuredMethod method, MethodRootMap roots, StructResultShape? returnShape, IReadOnlySet<int> promotedLocals,
        IReadOnlySet<int> projectedStores);
}

internal sealed class StructLanePlanner(IStructResultClassifier classifier, IStructLaneFieldResolver fields,
    IStructConventionCallClassifier calls, IStructResultCallClassifier results, ICilTypeOperandResolver types,
    IExceptionGroupEnumerator exceptionGroups) : IStructLanePlanner
{
    private readonly IStructResultCallClassifier _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly ICilTypeOperandResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IExceptionGroupEnumerator _exceptionGroups = exceptionGroups ??
        throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IStructConventionCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IStructResultClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IStructLaneFieldResolver _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public StructLanePlan Plan(StructuredMethod method, MethodRootMap roots, StructResultShape? returnShape,
        IReadOnlySet<int> promotedLocals, IReadOnlySet<int> projectedStores)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(promotedLocals);
        ArgumentNullException.ThrowIfNull(projectedStores);
        // A local an exception filter captures is read from the frame by the filter's funclet, so it keeps its slot. A
        // local the aggregate value plan promotes is that plan's: its reads and writes go to the plan's lanes, and it
        // materializes the local into its slot where something takes the whole value.
        var filterCaptures = FilterCapturedSlots.Find(method, _exceptionGroups, roots);
        bool Captured(int local) => filterCaptures?.Contains(new CapturedSlot(false, local)) == true || promotedLocals.Contains(local);
        var returns = returnShape is null ? null : ReturnBufferLocals.FindLanes(method, roots, returnShape, _fields.Resolve, Captured);
        var callResults = CallResultLanes.Find(method, roots, type => _classifier.Classify(type), _fields.Resolve,
            _results.ReturnsByConvention, Captured);
        var arguments = ArgumentLanes.Find(method, type => StructParameters.Shape(_classifier, type), _fields.Resolve, _calls.CallsBody,
            Captured);
        // A store into a lane writes the lane, and a local in lanes has no frame slot.
        var owned = projectedStores.Concat(arguments.Stores.Keys).Concat(returns?.Stores.Keys ?? []).ToHashSet();
        var laneLocals = callResults.Locals.Union(arguments.Locals.Keys).Union(returns?.Locals ?? []);
        var locals = method.Header.LocalSignatureTypes;
        var stores = CallResultStores.Find(method, type => _classifier.Classify(type), _results.ReturnsByConvention,
            instruction => instruction.Operation == CilOperation.StoreField
                ? _fields.Resolve(instruction)!.Value.Type
                : _types.Resolve(instruction, method.Header.MethodInstance),
            owned,
            local => locals[local].StackKind == CliValueKind.ValueType && !Captured(local) && !laneLocals.Contains(local));
        return new(returns, callResults.WithWholeStores(stores), arguments);
    }
}

// Lanes and arguments read in place are no roots: a lane holds its value only where nothing can collect (the lanes'
// whitelist), and an argument used only in the entry block before anything could collect is dead after it. Neither
// has storage a publication could read a reference field through.
internal static class LaneRoots
{
    public static MethodRootMap Exclude(MethodRootMap roots, IRootSlotAllocator slots, ImmutableHashSet<int> laneLocals,
        ImmutableHashSet<int> confinedArguments)
    {
        if (laneLocals.IsEmpty && confinedArguments.IsEmpty) return roots;
        bool Unrooted(RootSource source) =>
            source.Kind is RootSourceKind.Local or RootSourceKind.ManagedAddressLocal && laneLocals.Contains(source.Index) ||
            source.Kind is RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument && confinedArguments.Contains(source.Index);
        var safepoints = roots.Safepoints.ToImmutableDictionary(
            pair => pair.Key,
            pair => pair.Value with
            {
                Roots = [.. pair.Value.Roots.Where(source => !Unrooted(source))],
                ConstructorCallRoots = [.. pair.Value.ConstructorCallRoots.Where(source => !Unrooted(source))],
            });
        return roots with
        {
            Slots = slots.Allocate([.. safepoints.Values.OrderBy(safepoint => safepoint.IlOffset)]),
            Safepoints = safepoints,
        };
    }
}
