// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class RepeatedWriteDecider : IRepeatedWriteDecider
{
    public bool WritesTheSame(CilMethodBody body, ConstantCountedLoop loop, BlockWriteEffects effects)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(effects);
        var addressed = new HashSet<int>();
        var read = new HashSet<int>();
        var stored = new HashSet<int>();
        for (var index = loop.Jump + 1; index < loop.Increment; index++)
        {
            switch (body.Instructions[index])
            {
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    // Every address the body takes is a block write's destination or source.
                    if (!effects.Addresses.Contains(index)) return false;
                    addressed.Add(local);
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }:
                    read.Add(local);
                    break;
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    stored.Add(local);
                    break;
            }
        }
        return !addressed.Overlaps(stored) && !effects.Destinations.Overlaps(effects.Sources) &&
            !effects.Destinations.Overlaps(read) &&
            effects.Destinations.All(local => (uint)local < (uint)body.LocalSignatureTypes.Length &&
                body.LocalSignatureTypes[local].IsValueType);
    }
}
