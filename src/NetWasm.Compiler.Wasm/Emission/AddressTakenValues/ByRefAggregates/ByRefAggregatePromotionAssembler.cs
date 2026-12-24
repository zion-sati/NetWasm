// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal sealed class ByRefAggregatePromotionAssembler(
    IAggregateStorageSlotSelector slots,
    IProjectionTrafficDecider traffic) : IByRefAggregatePromotionAssembler
{
    private readonly IAggregateStorageSlotSelector _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IProjectionTrafficDecider _traffic = traffic ?? throw new ArgumentNullException(nameof(traffic));

    public ManagedByRefAggregatePromotionPlan Assemble(StructuredMethod method, ByRefOriginScan scan)
    {
        var retained = scan.Candidates.Where(pair => !scan.Rejected.Contains(pair.Key)).ToDictionary();
        if (retained.Count == 0)
        {
            return ManagedByRefAggregatePromotionPlan.Empty;
        }

        var projections = scan.Projections
            .Where(pair => retained.ContainsKey(pair.Value.ParameterIndex))
            .ToImmutableDictionary();
        var operations = method.Header.Instructions.ToDictionary(
            instruction => instruction.Offset,
            instruction => instruction.Operation);
        // A parameter's lanes are read and written where the caller's address points, so no call synchronizes them.
        var promoted = retained
            .Select(pair => (pair.Key, Plan: pair.Value with
            {
                StorageSlots = _slots.Select(
                    pair.Value.Size,
                    projections
                        .Where(projection => projection.Value.ParameterIndex == pair.Key)
                        .Select(projection => KeyValuePair.Create(
                            projection.Key,
                            new AddressTakenAggregateProjection(
                                pair.Key,
                                projection.Value.ByteOffset,
                                projection.Value.Size,
                                projection.Value.StackKind))),
                    operations,
                    synchronizationTouches: 0),
            }))
            .Where(parameter => _traffic.Decide(
                projections.Values.Count(projection => projection.ParameterIndex == parameter.Key),
                parameter.Plan.StorageSlots.Length))
            .ToDictionary(parameter => parameter.Key, parameter => parameter.Plan);
        if (promoted.Count == 0)
        {
            return ManagedByRefAggregatePromotionPlan.Empty;
        }

        return new(
            promoted.OrderBy(pair => pair.Key).ToImmutableDictionary(),
            projections
                .Where(pair => promoted.ContainsKey(pair.Value.ParameterIndex))
                .ToImmutableDictionary());
    }
}
