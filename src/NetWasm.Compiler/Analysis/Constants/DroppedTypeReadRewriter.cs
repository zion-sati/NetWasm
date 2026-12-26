// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A comparison of an object's type that folded leaves the read of the type for its null check. Where the flow across blocks
// proves the object is not null and the type is dropped, the object is dropped instead.
internal sealed class DroppedTypeReadRewriter(INonNullBodyFlow flow, INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly INonNullBodyFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method) return body;
        var reads = DroppedReads(body);
        if (reads.Count == 0) return body;
        reads.IntersectWith(_flow.Solve(body, method).ProvenReceivers);
        return reads.Count == 0 ? body : body with
        {
            Instructions = [.. body.Instructions.Select(instruction => reads.Contains(instruction.Offset)
                ? instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                : instruction)],
        };
    }

    private HashSet<int> DroppedReads(CilMethodBody body)
    {
        var instructions = body.Instructions;
        HashSet<int> reads = [];
        IReadOnlySet<int>? entries = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.GetObjectType) continue;
            entries ??= _entries.Find(body);
            var next = index + 1;
            while (instructions[next].Operation == CilOperation.Nop && !entries.Contains(instructions[next].Offset)) next++;
            if (instructions[next].Operation == CilOperation.Pop && !entries.Contains(instructions[next].Offset)) reads.Add(instructions[index].Offset);
        }
        return reads;
    }
}
