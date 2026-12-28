// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The objects that meet are planned together, against what is left of the limit after the ones before it.
internal sealed class FusionPlanner(
    INonFallthroughEntryFinder entries,
    IReplaceableAllocationFinder allocations,
    IObjectReplacementMethodReader methods,
    IAllocationGrouper groups,
    IObjectFusionPlanner objects,
    IPlannedCallMeasurer measurer) : IFusionPlanner
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IReplaceableAllocationFinder _allocations = allocations ?? throw new ArgumentNullException(nameof(allocations));
    private readonly IObjectReplacementMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IAllocationGrouper _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    private readonly IObjectFusionPlanner _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IPlannedCallMeasurer _measurer = measurer ?? throw new ArgumentNullException(nameof(measurer));

    private static readonly FusionPlan None = new([], 0);

    public FusionPlan Plan(MethodInstanceModel method, CilMethodBody body, int maximumInstructions)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject)) return None;
        var entries = _entries.Find(body);
        var allocations = _allocations.Find(body, entries);
        if (allocations.Count == 0) return None;
        var facts = _methods.Read(body, entries);
        var planned = new Dictionary<int, ObjectCall>();
        var left = maximumInstructions;
        foreach (var group in _groups.Group(facts, allocations))
        {
            if (_objects.Plan(facts, group) is not { IsDefaultOrEmpty: false } calls ||
                Measured(method, body, calls, group[0].Type, left) is not { } instructions)
            {
                continue;
            }
            left -= instructions;
            foreach (var call in calls) planned.TryAdd(call.Call, call);
        }
        return new([.. planned.Values.OrderBy(static call => call.Call)], maximumInstructions - left);
    }

    private int? Measured(MethodInstanceModel method, CilMethodBody body, ImmutableArray<ObjectCall> calls, CliTypeIdentity type, int limit)
    {
        var instructions = 0;
        foreach (var call in calls)
        {
            if (_measurer.Measure(method, call, body.Instructions[call.Call].InlinedFrom, type, limit - instructions) is not { } more) return null;
            instructions += more;
        }
        return instructions;
    }
}
