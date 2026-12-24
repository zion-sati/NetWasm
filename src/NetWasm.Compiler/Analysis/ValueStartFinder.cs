// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ValueStartFinder(IStackEffectResolver stack) : IValueStartFinder
{
    private readonly IStackEffectResolver _stack = stack ?? throw new ArgumentNullException(nameof(stack));

    public int? Find(ImmutableArray<CilInstruction> instructions, int end, int head)
    {
        var need = 1;
        for (var index = end; index >= head; index--)
        {
            if (instructions[index].Operation == CilOperation.Nop) continue;
            if (_stack.Resolve(instructions[index]) is not var (pops, pushes)) return null;
            need -= pushes;
            if (need < 0) return null;
            need += pops;
            if (need == 0) return index;
        }
        return null;
    }
}
