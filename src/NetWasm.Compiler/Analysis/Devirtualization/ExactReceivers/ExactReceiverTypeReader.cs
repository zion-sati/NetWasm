// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal sealed class ExactReceiverTypeReader(IPushedArrayTypeReader arrays, IStoreReachDecider stores) : IExactReceiverTypeReader
{
    private readonly IPushedArrayTypeReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
    private readonly IStoreReachDecider _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public CliTypeIdentity? Read(CilMethodBody body, int receiver, bool constrained, ReceiverFacts facts)
    {
        var instruction = body.Instructions[receiver];
        // Only a load of a local asks what the stores of locals give.
        if (!constrained && _arrays.Read(body, instruction, instruction.Operation == CilOperation.LoadLocal
                ? facts.Arrays.Value
                : ImmutableDictionary<int, CliTypeIdentity>.Empty) is { } array)
        {
            return array;
        }
        return instruction is { Operand: CilOperand.Index local } &&
            instruction.Operation == (constrained ? CilOperation.LoadLocalAddress : CilOperation.LoadLocal) &&
            facts.Allocations.Value.TryGetValue(local.Value, out var allocation) &&
            allocation.Stores.Any(store => _stores.Reaches(body, facts.Places.Value.Blocks, facts.Places.Value.Dominators, store, receiver))
                ? allocation.Type
                : null;
    }
}
