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
internal sealed class ReturnedLaneAccessPlanner(ILaneAccessReader accesses, ILanePreservationClassifier preservation)
    : IReturnedLaneAccessPlanner
{
    private readonly ILaneAccessReader _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public LaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int local, StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var first = 0;
        while (!CilOperandReader.RefersToLocal(instructions[first], local)) first++;
        if (instructions[first].Operation != CilOperation.LoadLocalAddress ||
            instructions[first + 1].Operation != CilOperation.InitializeObject)
        {
            return null;
        }
        var pushes = ImmutableArray.CreateBuilder<int>();
        for (var index = first; index < instructions.Length - 1; index++)
        {
            if (!_preservation.Preserves(instructions[index].Operation)) return null;
            if (!CilOperandReader.RefersToLocal(instructions[index], local)) continue;
            if (instructions[index].Operation != CilOperation.LoadLocalAddress) return null;
            pushes.Add(index);
        }
        return _accesses.Read(instructions, pushes.ToImmutable(), shape);
    }
}
