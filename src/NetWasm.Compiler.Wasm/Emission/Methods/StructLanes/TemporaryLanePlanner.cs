// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// The local is cleared, then stored field by field, with nothing that could collect or take the lanes before the call.
internal sealed class TemporaryLanePlanner(IInstanceFieldPlaceReader fields, ILanePreservationClassifier preservation)
    : ITemporaryLanePlanner
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public TemporaryLanes? Plan(ImmutableArray<CilInstruction> instructions, int local, int load, int call, StructResultShape shape)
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
        addresses.Add(instructions[first].Offset);
        var stores = ImmutableArray.CreateBuilder<(int, int)>();
        for (var index = first + 2; index < call; index++)
        {
            if (index == load) continue;
            var instruction = instructions[index];
            if (!_preservation.Preserves(instruction.Operation)) return null;
            if (!CilOperandReader.RefersToLocal(instruction, local)) continue;
            // The address's store, as the scalar replacer writes it: one push of the value, then the stfld.
            var store = index + 2;
            if (instruction.Operation != CilOperation.LoadLocalAddress || store >= load ||
                !IsSinglePush(instructions[index + 1].Operation) || CilOperandReader.RefersToLocal(instructions[index + 1], local) ||
                instructions[store].Operation != CilOperation.StoreField || _fields.Read(instructions[store]) is not { } stored ||
                shape.LaneOf(stored.Offset, stored.Type) is not (>= 0 and var lane))
            {
                return null;
            }
            addresses.Add(instruction.Offset);
            stores.Add((instructions[store].Offset, lane));
        }
        // The call's argument is the temporary's last use: lanes have no storage a later read could find (a span built
        // for one call and passed whole to another, as IPAddress's span is after SocketAddressPal fills it).
        for (var index = call + 1; index < instructions.Length; index++)
        {
            if (CilOperandReader.RefersToLocal(instructions[index], local)) return null;
        }
        return new(addresses.ToImmutable(), stores.ToImmutable(), instructions[first + 1].Offset);
    }

    private static bool IsSinglePush(CilOperation operation) => operation is CilOperation.LoadLocal or
        CilOperation.LoadArgument or CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress or
        CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or
        CilOperation.LoadNull;
}
