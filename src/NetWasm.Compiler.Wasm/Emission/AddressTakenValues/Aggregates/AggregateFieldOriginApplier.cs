// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

// A field access through the address of a tracked aggregate is a projection of its lanes; storing an address, or
// reaching a field through an address that may be more than one local's, is an escape.
internal sealed class AggregateFieldOriginApplier(IAggregateFieldProjectionReader projections) : IFieldOriginApplier
{
    private readonly IAggregateFieldProjectionReader _projections = projections ?? throw new ArgumentNullException(nameof(projections));

    public bool Apply(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadField:
                Load(scan, instruction, origins);
                return true;
            case CilOperation.StoreField:
                Store(scan, instruction, origins);
                return true;
            default:
                return false;
        }
    }

    private void Load(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins)
    {
        if (origins.Count == 0)
        {
            return;
        }

        var receivers = origins[^1];
        origins.RemoveAt(origins.Count - 1);
        Record(scan, instruction, receivers);
        origins.Add([]);
    }

    private void Store(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins)
    {
        if (origins.Count < 2)
        {
            foreach (var origin in origins) scan.Rejected.UnionWith(origin);
            origins.Clear();
            return;
        }

        var receivers = origins[^2];
        scan.Rejected.UnionWith(origins[^1]);
        origins.RemoveRange(origins.Count - 2, 2);
        Record(scan, instruction, receivers);
    }

    private void Record(AddressOriginScan scan, CilInstruction instruction, ImmutableHashSet<int> receivers)
    {
        if (receivers.Count == 0)
        {
            return;
        }

        if (receivers.Count == 1 &&
            _projections.Read(scan.Promoted[receivers.Single()], instruction.Operand) is { } field)
        {
            scan.Projections.Add(instruction.Offset, new(receivers.Single(), field.ByteOffset, field.Size, field.StackKind));
        }
        else
        {
            scan.Rejected.UnionWith(receivers);
        }
    }
}
