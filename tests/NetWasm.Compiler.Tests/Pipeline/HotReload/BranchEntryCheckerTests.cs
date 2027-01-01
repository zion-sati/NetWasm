// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class BranchEntryCheckerTests
{
    // The second and the third of five instructions, which start at 10 and 20.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 10)]
    [InlineData(true, 20)]
    [InlineData(false, 30)]
    public void ABranchToOneOfThemEntersThem(bool isEntered, int offset)
    {
        Assert.Equal(isEntered, IsEntered(new CilOperand.BranchTarget(offset)));
        Assert.Equal(isEntered, IsEntered(new CilOperand.SwitchTargets([40, offset])));
    }

    [Fact]
    public void NothingElseDoes() => Assert.False(IsEntered(new CilOperand.ConstantI4(10)));

    private static bool IsEntered(CilOperand last) => new BranchEntryChecker().IsEntered(
        [Nop(0), Nop(10), Nop(20), Nop(30), new(40, 50, CilOperation.Branch, last)], 1, 2);

    private static CilInstruction Nop(int offset) => new(offset, offset + 10, CilOperation.Nop, new CilOperand.None());
}
