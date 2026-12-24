// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class CallResultReadPlanner(IInstanceFieldPlaceReader fields, ILanePreservationClassifier preservation)
    : ICallResultReadPlanner
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public ImmutableArray<CallResultRead> Plan(ImmutableArray<CilInstruction> instructions, int call, int local, int references,
        StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var reads = ImmutableArray.CreateBuilder<CallResultRead>();
        // The store into the local is its first reference. After the last read, anything may take the lanes.
        for (var index = call + 2; index < instructions.Length && reads.Count + 1 < references; index++)
        {
            var instruction = instructions[index];
            if (!CilOperandReader.RefersToLocal(instruction, local))
            {
                if (!_preservation.Preserves(instruction.Operation)) return [];
                continue;
            }
            if (instruction.Operation != CilOperation.LoadLocalAddress || AddressConsumer.Find(instructions, index) is not { } consumer ||
                instructions[consumer].Operation != CilOperation.LoadField ||
                _fields.Read(instructions[consumer]) is not { } accessed ||
                shape.LaneOf(accessed.Offset, accessed.Type) is not (>= 0 and var lane))
            {
                return [];
            }
            reads.Add(new(instruction.Offset, instructions[consumer].Offset, lane));
        }
        return reads.Count + 1 == references ? reads.ToImmutable() : [];
    }
}
