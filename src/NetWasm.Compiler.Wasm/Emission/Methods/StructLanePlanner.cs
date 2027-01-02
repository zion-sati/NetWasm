// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The struct locals a method keeps in Wasm locals (lanes) instead of its value frame: the local a return of results
// returns (ReturnedLaneFinder), the locals calls store their results in (CallResultLaneFinder) and the temporaries
// built field by field for a call that takes them by their fields (ArgumentLaneFinder); and the call results stored whole
// from their lanes (CallResultStoreFinder) or returned from them (ReturnedCallFinder).
internal sealed record StructLanePlan(ReturnLanePlan? Return, CallResultLanePlan CallResults, ArgumentLanePlan Arguments)
{
    public static StructLanePlan Empty { get; } = new(null, CallResultLanePlan.Empty, ArgumentLanePlan.Empty);

    // Every local in lanes.
    public ImmutableHashSet<int> Locals { get; } =
        CallResults.Locals.Union(Arguments.Locals.Keys).Union(Return?.Locals ?? []);

    // The stores that write a lane.
    public ImmutableHashSet<int> Stores { get; } = [.. Arguments.Stores.Keys, .. Return?.Stores.Keys ?? []];
}

// A local an exception filter captures is read from the frame by the filter's funclet, so it keeps its slot. A local the
// aggregate value plan promotes is that plan's: its reads and writes go to the plan's lanes, and it materializes the
// local into its slot where something takes the whole value.
internal sealed class StructLanePlanner(ILocalReferenceReader references, IFilterCaptureFinder captures, IReturnedLaneFinder returned,
    ICallResultLaneFinder callResults, IArgumentLaneFinder arguments, ICallResultStoreFinder stores,
    IReturnedCallFinder returnedCalls) : IStructLanePlanner
{
    private readonly ILocalReferenceReader _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IFilterCaptureFinder _captures = captures ?? throw new ArgumentNullException(nameof(captures));
    private readonly IReturnedLaneFinder _returned = returned ?? throw new ArgumentNullException(nameof(returned));
    private readonly ICallResultLaneFinder _callResults = callResults ?? throw new ArgumentNullException(nameof(callResults));
    private readonly IArgumentLaneFinder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly ICallResultStoreFinder _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IReturnedCallFinder _returnedCalls = returnedCalls ?? throw new ArgumentNullException(nameof(returnedCalls));

    public StructLanePlan Plan(StructuredMethod method, MethodRootMap roots, StructResultShape? returnShape,
        IReadOnlySet<int> promotedLocals, IReadOnlySet<int> projectedStores)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(promotedLocals);
        ArgumentNullException.ThrowIfNull(projectedStores);
        var captured = promotedLocals.ToHashSet();
        captured.UnionWith((_captures.Find(method, roots) ?? []).Where(static slot => !slot.IsArgument).Select(static slot => slot.Index));
        var localReferences = _references.Read(method);
        var returns = returnShape is null ? null : _returned.Find(method, returnShape, localReferences, captured);
        var results = _callResults.Find(method, localReferences, captured);
        if (returnShape is not null && _returnedCalls.Find(method, returnShape) is { IsEmpty: false } passedOn)
        {
            returns = (returns ?? ReturnLanePlan.Empty(returnShape)).WithReturns(passedOn.Keys);
            results = results.WithCalls(passedOn.Values, returnShape);
        }
        var passed = _arguments.Find(method, localReferences, captured);
        var lanes = new StructLanePlan(returns, results, passed);
        // A store into a lane writes the lane, and a local in lanes has no frame slot.
        var owned = projectedStores.Concat(lanes.Stores).ToHashSet();
        captured.UnionWith(lanes.Locals);
        return lanes with { CallResults = results.WithWholeStores(_stores.Find(method, owned, captured)) };
    }
}
