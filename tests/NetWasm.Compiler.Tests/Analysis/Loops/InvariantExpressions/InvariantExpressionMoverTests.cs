// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class InvariantExpressionMoverTests
{
    [Fact]
    public void CopiesTheRunAheadAndLoadsItsValueInItsPlace()
    {
        var code = Numbered(I(CilOperation.Nop), I(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 4),
            I(CilOperation.LoadInt32, 1), I(CilOperation.Return));
        List<CilInstruction> prefix = [I(CilOperation.Nop), I(CilOperation.Nop)];
        var replacements = code.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();

        new InvariantExpressionMover().Move(prefix, replacements, code, [-1, -1, 4, -1, -1], first: 1, last: 4, local: 7);

        // The run's three instructions after what was there, its branch past the run on the store that keeps the value.
        Assert.Equal([CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.StoreLocal],
            prefix.Skip(2).Select(static instruction => instruction.Operation));
        Assert.Equal([1, 2, 3], prefix[2..^1].Select(static instruction => instruction.LineOffset));
        Assert.Equal(RenumberedInstructions.Local(5), prefix[3].Operand);
        Assert.Equal(new CilOperand.Index(7), prefix[^1].Operand);
        var load = Assert.Single(replacements[1]);
        Assert.Equal((CilOperation.LoadLocal, (CilOperand)new CilOperand.Index(7)), (load.Operation, load.Operand));
        Assert.Empty(replacements[2]);
        Assert.Empty(replacements[3]);
        Assert.Same(code[4], Assert.Single(replacements[4]));
    }
}
