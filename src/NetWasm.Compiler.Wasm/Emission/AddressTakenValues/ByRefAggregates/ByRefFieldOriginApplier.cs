// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// A field of a promoted parameter's aggregate is a projection of its lanes, or the address of one.
internal sealed class ByRefFieldOriginApplier(IAggregateFieldProjectionReader projections) : IByRefFieldOriginApplier
{
    private readonly IAggregateFieldProjectionReader _projections = projections ?? throw new ArgumentNullException(nameof(projections));

    public bool Apply(ByRefOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<ByRefOrigin>> origins)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadField:
                if (TryConsume(scan, instruction, origins, out var loaded))
                {
                    scan.Projections.Add(instruction.Offset, loaded);
                }
                origins.Add([]);
                return true;
            case CilOperation.StoreField:
                Store(scan, instruction, origins);
                return true;
            case CilOperation.LoadFieldAddress:
                if (TryConsume(scan, instruction, origins, out var addressed))
                {
                    origins.Add([new(addressed.ParameterIndex, addressed)]);
                }
                else
                {
                    origins.Add([]);
                }
                return true;
            default:
                return false;
        }
    }

    private void Store(ByRefOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<ByRefOrigin>> origins)
    {
        if (origins.Count < 2)
        {
            scan.Rejected.UnionWith(origins.SelectMany(set => set).Select(origin => origin.ParameterIndex));
            origins.Clear();
            return;
        }

        scan.Rejected.UnionWith(origins[^1].Select(origin => origin.ParameterIndex));
        origins.RemoveAt(origins.Count - 1);
        if (TryConsume(scan, instruction, origins, out var projection))
        {
            scan.Projections.Add(instruction.Offset, projection);
        }
    }

    // Takes the receiver off the stack: the projection the field makes of a promoted parameter, when it is one.
    private bool TryConsume(
        ByRefOriginScan scan,
        CilInstruction instruction,
        List<ImmutableHashSet<ByRefOrigin>> origins,
        out ManagedByRefAggregateProjection projection)
    {
        projection = null!;
        if (origins.Count == 0)
        {
            return false;
        }

        var receivers = origins[^1];
        origins.RemoveAt(origins.Count - 1);
        if (receivers.Count == 0)
        {
            return false;
        }

        if (receivers.Count != 1 || receivers.Single().Projection is not null)
        {
            scan.Rejected.UnionWith(receivers.Select(origin => origin.ParameterIndex));
            return false;
        }

        var index = receivers.Single().ParameterIndex;
        if (!scan.Candidates.TryGetValue(index, out var candidate) ||
            _projections.Read(candidate.Type, instruction.Operand) is not { } field)
        {
            scan.Rejected.Add(index);
            return false;
        }

        projection = new(index, field.ByteOffset, field.Size, field.StackKind, AddressAlreadyProjected: false);
        return true;
    }
}
