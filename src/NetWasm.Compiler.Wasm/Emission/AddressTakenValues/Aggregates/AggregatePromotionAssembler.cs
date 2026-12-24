// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal sealed class AggregatePromotionAssembler(
    IAggregateStorageSlotSelector slots,
    IProjectionTrafficDecider traffic,
    IAggregateSynchronizationPlanner synchronizations) : IAggregatePromotionAssembler
{
    private readonly IAggregateStorageSlotSelector _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IProjectionTrafficDecider _traffic = traffic ?? throw new ArgumentNullException(nameof(traffic));
    private readonly IAggregateSynchronizationPlanner _synchronizations = synchronizations ?? throw new ArgumentNullException(nameof(synchronizations));

    public AddressTakenAggregatePromotionPlan Assemble(
        StructuredMethod method,
        IReadOnlyDictionary<int, AddressTakenAggregateLocalPlan> candidates,
        AddressOriginScan scan)
    {
        var retained = candidates.Where(pair => !scan.Rejected.Contains(pair.Key)).ToDictionary();
        if (retained.Count == 0)
        {
            return AddressTakenAggregatePromotionPlan.Empty;
        }

        var projections = scan.Projections
            .Where(pair => retained.ContainsKey(pair.Value.LocalIndex))
            .ToImmutableDictionary();
        var operations = method.Header.Instructions.ToDictionary(
            instruction => instruction.Offset,
            instruction => instruction.Operation);
        var promoted = retained
            .Select(pair => (pair.Key, Plan: pair.Value with
            {
                StorageSlots = _slots.Select(
                    pair.Value.Size,
                    projections.Where(projection => projection.Value.LocalIndex == pair.Key),
                    operations,
                    scan.Synchronizations.Values.Count(call => call.Locals.Contains(pair.Key)) +
                    scan.Synchronizations.Values.Count(call => call.Reloads.Contains(pair.Key))),
            }))
            .Where(local => _traffic.Decide(
                projections.Values.Count(projection => projection.LocalIndex == local.Key),
                local.Plan.StorageSlots.Length))
            .ToDictionary(local => local.Key, local => local.Plan);
        if (promoted.Count == 0)
        {
            return AddressTakenAggregatePromotionPlan.Empty;
        }

        projections = projections
            .Where(pair => promoted.ContainsKey(pair.Value.LocalIndex))
            .ToImmutableDictionary();
        return new(
            promoted.OrderBy(pair => pair.Key).ToImmutableDictionary(),
            projections,
            _synchronizations.Plan(method, [.. promoted.Keys], projections, scan.Synchronizations));
    }
}
