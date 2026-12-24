// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// Locals of another declared type, such as IEnumerable<T>, that every store
// gives a value of one SZ array type, and whose address is never taken. A
// read before any store sees null, which the array helper rejects as the
// interface call would.
internal sealed class ArrayLocalFinder(IPushedArrayTypeReader arrays) : IArrayLocalFinder
{
    private readonly IPushedArrayTypeReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body, StackSlotProducers producers)
    {
        var stored = new Dictionary<int, CliTypeIdentity?>();
        var exposed = new HashSet<int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            switch (body.Instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    var type = producers.FindTop(index) is { } producer
                        ? _arrays.Read(body, body.Instructions[producer], ImmutableDictionary<int, CliTypeIdentity>.Empty)
                        : null;
                    stored[local] = !stored.TryGetValue(local, out var previous) || Equals(previous, type) ? type : null;
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var address } }:
                    exposed.Add(address);
                    break;
            }
        }
        return stored
            .Where(pair => pair.Value is not null && !exposed.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value!);
    }
}
