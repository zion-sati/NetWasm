// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// An address of a struct field is an address of the local's lanes too, as many bytes into it, and so is each of the two a dup
// leaves.
internal sealed class LaneAccessReader(IInstanceFieldPlaceReader fields) : ILaneAccessReader
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public LaneAccesses? Read(ImmutableArray<CilInstruction> instructions, ImmutableArray<int> pushes, StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var addresses = ImmutableArray.CreateBuilder<int>();
        var stores = ImmutableDictionary.CreateBuilder<int, int>();
        var loads = ImmutableDictionary.CreateBuilder<int, int>();
        var clears = ImmutableArray.CreateBuilder<int>();
        var pending = new Stack<PushedAddress>();
        foreach (var push in pushes)
        {
            addresses.Add(instructions[push].Offset);
            pending.Push(new(push, Above: 0, Bytes: 0, IsWhole: true));
        }
        while (pending.TryPop(out var address))
        {
            if (AddressConsumer.Find(instructions, address.Push, address.Above) is not { } at) return null;
            var taken = instructions[at];
            switch (taken.Operation)
            {
                case CilOperation.InitializeObject when address.IsWhole:
                    clears.Add(taken.Offset);
                    break;
                case CilOperation.StoreField or CilOperation.LoadField:
                    if (_fields.Read(taken) is not { } accessed ||
                        shape.LaneOf(address.Bytes + accessed.Offset, accessed.Type) is not (>= 0 and var lane))
                    {
                        return null;
                    }
                    (taken.Operation == CilOperation.StoreField ? stores : loads)[taken.Offset] = lane;
                    break;
                case CilOperation.LoadFieldAddress:
                    if (_fields.Read(taken) is not { } inner) return null;
                    addresses.Add(taken.Offset);
                    pending.Push(new(at, Above: 0, address.Bytes + inner.Offset, IsWhole: false));
                    break;
                case CilOperation.Duplicate:
                    addresses.Add(taken.Offset);
                    pending.Push(address with { Push = at, Above = 0 });
                    pending.Push(address with { Push = at, Above = 1 });
                    break;
                default:
                    return null;
            }
        }
        return new(addresses.ToImmutable(), stores.ToImmutable(), loads.ToImmutable(), clears.ToImmutable());
    }

    // An address the instruction at the index pushed, under as many other values, of the bytes that far into the local.
    private readonly record struct PushedAddress(int Push, int Above, int Bytes, bool IsWhole);
}
