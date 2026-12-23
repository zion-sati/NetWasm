// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class LaneRootExcluder(IRootSourceRemover sources, IUnwrittenStackValueFinder stackValues) : ILaneRootExcluder
{
    private readonly IRootSourceRemover _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly IUnwrittenStackValueFinder _stackValues = stackValues ?? throw new ArgumentNullException(nameof(stackValues));

    public MethodRootMap Exclude(MethodRootMap roots, StructuredMethod method, StructLanePlan lanes, FieldArgumentPlan arguments)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(lanes);
        ArgumentNullException.ThrowIfNull(arguments);
        var laneLocals = lanes.Locals;
        var confined = arguments.Confined;
        var unwritten = _stackValues.Find(method, UnwrittenPushes(lanes, arguments));
        if (laneLocals.IsEmpty && confined.IsEmpty && unwritten.IsEmpty) return roots;
        return _sources.Remove(roots, (offset, source) =>
            source.Kind is RootSourceKind.Local or RootSourceKind.ManagedAddressLocal && laneLocals.Contains(source.Index) ||
            source.Kind is RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument && confined.Contains(source.Index) ||
            source.Kind is RootSourceKind.EvaluationStack or RootSourceKind.ManagedAddressEvaluationStack &&
            unwritten.Contains((offset, source.Index)));
    }

    // The loads and calls that push a value and leave it in its lanes or parameters, and the loads of the address of a
    // lane local or of an argument in place, neither of which has one.
    private static ImmutableHashSet<int> UnwrittenPushes(StructLanePlan lanes, FieldArgumentPlan arguments) =>
        arguments.ForwardedLoads.Union(arguments.FieldAddresses)
            .Union(lanes.Arguments.WholeLoads.Keys).Union(lanes.Arguments.Addresses)
            .Union(lanes.CallResults.Calls.Keys).Union(lanes.CallResults.Addresses)
            .Union(lanes.Return is { } returned ? returned.WholeLoads.Union(returned.Addresses) : []);
}
