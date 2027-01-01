// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class CallResultReadPlanner(ILaneAccessReader accesses, ILanePreservationClassifier preservation)
    : ICallResultReadPlanner
{
    private readonly ILaneAccessReader _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public LaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int call, int local, int references, StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var first = call + 2;
        ImmutableArray<int> pushes =
            [.. Enumerable.Range(first, instructions.Length - first).Where(index => CilOperandReader.RefersToLocal(instructions[index], local))];
        // The store into the local is its other reference.
        if (pushes.IsEmpty || pushes.Length + 1 != references ||
            pushes.Any(index => instructions[index].Operation != CilOperation.LoadLocalAddress) ||
            _accesses.Read(instructions, pushes, shape) is not { Stores.IsEmpty: true, Clears.IsEmpty: true } found)
        {
            return null;
        }
        // After the last read, anything may take the lanes.
        var unread = found.Loads.Count;
        for (var index = first; unread > 0; index++)
        {
            if (found.Loads.ContainsKey(instructions[index].Offset)) unread--;
            else if (!_preservation.Preserves(instructions[index].Operation)) return null;
        }
        return found;
    }
}
