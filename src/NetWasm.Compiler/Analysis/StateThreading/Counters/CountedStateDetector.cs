// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

// Looks at neighboring instructions only, so a body without such a state costs one pass over its code.
internal sealed class CountedStateDetector(ICountingStoreFinder counting) : ICountedStateDetector
{
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public bool Detect(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var stores = _counting.Find(body.Instructions);
        if (stores.IsEmpty) return false;
        // A rewrite before may have left nops between the instructions.
        var code = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var counted = code.Where(instruction => stores.Contains(instruction.Offset)).Select(static store => store.Operand).ToHashSet();
        return Enumerable.Range(0, Math.Max(0, code.Length - 3)).Any(index =>
            code[index].Operation == CilOperation.LoadLocal && counted.Contains(code[index].Operand) &&
            code[index + 1].Operation == CilOperation.LoadInt32 && code[index + 2].Operation == CilOperation.Subtract &&
            !stores.Contains(code[index + 3].Offset));
    }
}
