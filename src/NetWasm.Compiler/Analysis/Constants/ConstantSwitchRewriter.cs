// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A switch on a constant takes one case. Where an ldc.i4 pushes the value a lowered switch's chain of tests reads
// (ILoweredSwitchTestReader), each test of another value never succeeds: its ldc.i4 becomes a pop and its bne.un a br to the
// next test, which leaves the stack as it was. The test of the value cannot fail: its ldc.i4 becomes a pop and its bne.un
// a nop, so control goes on to its case. The tests after it, the default and every case only another test reached are
// then unreachable, and where no test has the value the default alone is reached. Folding a branch-free operation on
// constants first (`ldc.i4 k; ldc.i4 n; sub` before a switch whose lowest case is n) gives the ldc.i4 the rule reads.
internal sealed class ConstantSwitchRewriter(IBranchOperandCounter branches, ILoweredSwitchTestReader switchTests) : IMethodRewriteRule
{
    private readonly IBranchOperandCounter _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly ILoweredSwitchTestReader _switchTests = switchTests ?? throw new ArgumentNullException(nameof(switchTests));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        IReadOnlyDictionary<int, int>? entries = null;
        for (var position = 0; position + 1 < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ||
                instructions[position + 1].Operation != CilOperation.Duplicate)
            {
                continue;
            }
            entries ??= _branches.Count(instructions);
            for (var test = position + 1;
                _switchTests.Read(instructions, test, entries, first: test == position + 1) is { } read;
                test += LoweredSwitchTest.Length)
            {
                rewritten ??= instructions.ToBuilder();
                var taken = read.Value == value;
                rewritten[test + 1] = instructions[test + 1] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                rewritten[test + 2] = taken
                    ? instructions[test + 2] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                    : instructions[test + 2] with { Operation = CilOperation.Branch };
                if (taken)
                {
                    break;
                }
            }
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }
}
