// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class LoopEntryDeciderTests
{
    // Instructions 0 to 3 lead in, 4 is the counter's constant, 5 its store, 6 the jump and 15 the test's branch.
    private static readonly ConstantCountedLoop Loop = new(6, 9, 13, 0);

    [Fact]
    public void OnlyItsOwnBranchesEnterTheLoop() => Assert.True(Decide(null, 0));

    [Theory]
    [InlineData(0, 4, true)]
    [InlineData(0, 5, false)]
    [InlineData(0, 9, false)]
    [InlineData(0, 15, false)]
    [InlineData(0, 16, true)]
    [InlineData(17, 5, false)]
    [InlineData(17, 0, true)]
    public void ABranchFromElsewhereMissesTheStoreThroughTheTest(int branch, int target, bool expected) =>
        Assert.Equal(expected, Decide(branch, target));

    private static bool Decide(int? branch, int target)
    {
        var code = new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop)
            .Loop(0, body => body.Op(CilOperation.Nop).Op(CilOperation.Nop)).Op(CilOperation.Nop).Op(CilOperation.Nop).Return().Build();
        Assert.Equal(CilOperation.BranchIfLessThanSigned, code[Loop.Condition + 2].Operation);
        return new LoopEntryDecider().IsEnteredOnlyFromAbove(branch is not { } index ? code : code.SetItem(index,
            code[index] with { Operation = CilOperation.Branch, Operand = new CilOperand.BranchTarget(target) }), Loop);
    }
}
