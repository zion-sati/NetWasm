// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class RepeatedReadDecider : IRepeatedReadDecider
{
    public bool ReadsTheSame(CilMethodBody body, ConstantCountedLoop loop)
    {
        ArgumentNullException.ThrowIfNull(body);
        var written = new HashSet<int>();
        var readFirst = new HashSet<int>();
        for (var index = loop.Jump + 1; index < loop.Increment; index++)
        {
            switch (body.Instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    written.Add(local);
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } when !written.Contains(local):
                    readFirst.Add(local);
                    break;
            }
        }
        return !readFirst.Overlaps(written);
    }
}
