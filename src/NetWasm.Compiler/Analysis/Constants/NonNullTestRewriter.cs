// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A brtrue or brfalse that tests a reference the flow across blocks proves is not null (NonNullValueFlow) tests 1 instead,
// which constant branch folding takes. ConstantValueFlow, which that folding reads, knows no argument, and nothing of what
// an earlier test said: an inlined operator tests its source for null, then as each type it knows, each in a local of its
// own.
internal sealed class NonNullTestRewriter(INonNullBodyFlow flow) : IMethodRewriteRule
{
    private readonly INonNullBodyFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method ||
            !body.Instructions.Any(static instruction => instruction.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse))
        {
            return body;
        }
        var proven = _flow.Solve(body, method).ProvenTests;
        if (proven.IsEmpty) return body;
        var tests = proven.ToHashSet();
        return RenumberedInstructions.Splice(body, [.. body.Instructions.Select(instruction => tests.Contains(instruction.Offset)
            ? new List<CilInstruction>
            {
                instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(1) },
                instruction,
            }
            : [instruction])]);
    }
}
