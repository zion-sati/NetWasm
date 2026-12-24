// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class InnermostScopeFinder : IInnermostScopeFinder
{
    public int[] Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes)
    {
        var ranges = scopes.Ranges;
        var innermost = new int[instructions.Length];
        var open = new Stack<int>();
        var next = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            var offset = instructions[index].Offset;
            while (open.Count > 0 && ranges[open.Peek()].End <= offset) open.Pop();
            while (next < ranges.Length && ranges[next].Start <= offset)
            {
                while (open.Count > 0 && !ranges[open.Peek()].Holds(ranges[next])) open.Pop();
                if (ranges[next].End > offset) open.Push(next);
                next++;
            }
            innermost[index] = open.Count > 0 ? open.Peek() : -1;
        }
        return innermost;
    }
}
