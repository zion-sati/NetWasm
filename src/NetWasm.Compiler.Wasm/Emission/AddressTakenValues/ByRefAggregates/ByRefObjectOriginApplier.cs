// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// A value loaded or stored through the address of a promoted parameter's field is that field's projection when it
// has the field's kind and size.
internal sealed class ByRefObjectOriginApplier(
    ICilTypeOperandResolver typeOperands,
    IValueLayoutProvider values) : IByRefObjectOriginApplier
{
    private readonly ICilTypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public bool Apply(ByRefOriginScan scan, StructuredMethodHeader header, CilInstruction instruction,
        List<ImmutableHashSet<ByRefOrigin>> origins)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadObject:
                if (TryConsume(scan, header, instruction, origins, out var loaded))
                {
                    scan.Projections.Add(instruction.Offset, loaded);
                }
                origins.Add([]);
                return true;
            case CilOperation.StoreObject:
                Store(scan, header, instruction, origins);
                return true;
            default:
                return false;
        }
    }

    private void Store(ByRefOriginScan scan, StructuredMethodHeader header, CilInstruction instruction,
        List<ImmutableHashSet<ByRefOrigin>> origins)
    {
        if (origins.Count < 2)
        {
            scan.Rejected.UnionWith(origins.SelectMany(set => set).Select(origin => origin.ParameterIndex));
            origins.Clear();
            return;
        }

        scan.Rejected.UnionWith(origins[^1].Select(origin => origin.ParameterIndex));
        origins.RemoveAt(origins.Count - 1);
        if (TryConsume(scan, header, instruction, origins, out var projection))
        {
            scan.Projections.Add(instruction.Offset, projection);
        }
    }

    // Takes the address off the stack: the projection the access makes, when the address is a promoted field's.
    private bool TryConsume(
        ByRefOriginScan scan,
        StructuredMethodHeader header,
        CilInstruction instruction,
        List<ImmutableHashSet<ByRefOrigin>> origins,
        out ManagedByRefAggregateProjection projection)
    {
        projection = null!;
        if (origins.Count == 0)
        {
            return false;
        }

        var addresses = origins[^1];
        origins.RemoveAt(origins.Count - 1);
        if (addresses.Count == 0)
        {
            return false;
        }

        if (addresses.Count != 1 || addresses.Single().Projection is not { } field)
        {
            scan.Rejected.UnionWith(addresses.Select(origin => origin.ParameterIndex));
            return false;
        }

        var accessed = _typeOperands.Resolve(instruction, header.MethodInstance);
        if (accessed.StackKind != field.StackKind || _values.GetValueLayout(accessed).Size != field.Size)
        {
            scan.Rejected.Add(field.ParameterIndex);
            return false;
        }

        projection = field with { AddressAlreadyProjected = true };
        return true;
    }
}
