// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// The local is first cleared (`ldloca V; initobj`), then used only through field accesses to the shape's fields, and
// nothing between its first reference and the last instruction may collect or take the lanes: they hold references no
// root map covers.
internal sealed class ReturnedLaneAccessPlanner(IInstanceFieldPlaceReader fields, ILanePreservationClassifier preservation)
    : IReturnedLaneAccessPlanner
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public ReturnedLaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int local, StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var first = 0;
        while (!CilOperandReader.RefersToLocal(instructions[first], local)) first++;
        if (instructions[first].Operation != CilOperation.LoadLocalAddress ||
            instructions[first + 1].Operation != CilOperation.InitializeObject)
        {
            return null;
        }
        var addresses = ImmutableArray.CreateBuilder<int>();
        var stores = ImmutableDictionary.CreateBuilder<int, int>();
        var loads = ImmutableDictionary.CreateBuilder<int, int>();
        var clears = ImmutableArray.CreateBuilder<int>();
        for (var index = first; index < instructions.Length - 1; index++)
        {
            var instruction = instructions[index];
            if (!_preservation.Preserves(instruction.Operation)) return null;
            if (!CilOperandReader.RefersToLocal(instruction, local)) continue;
            if (instruction.Operation != CilOperation.LoadLocalAddress || AddressConsumer.Find(instructions, index) is not { } at)
            {
                return null;
            }
            addresses.Add(instruction.Offset);
            var taken = instructions[at];
            if (taken.Operation == CilOperation.InitializeObject)
            {
                clears.Add(taken.Offset);
                continue;
            }
            if (taken.Operation is not (CilOperation.StoreField or CilOperation.LoadField) ||
                _fields.Read(taken) is not { } accessed || shape.LaneOf(accessed.Offset, accessed.Type) is not (>= 0 and var lane))
            {
                return null;
            }
            (taken.Operation == CilOperation.StoreField ? stores : loads)[taken.Offset] = lane;
        }
        return new(addresses.ToImmutable(), stores.ToImmutable(), loads.ToImmutable(), clears.ToImmutable());
    }
}
