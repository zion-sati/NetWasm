// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// A store to a local that nothing reads becomes a pop.
public sealed class UnreadStoreRewriterTests
{
    private readonly UnreadStoreRewriter _rewriter = new();

    [Fact]
    public void RejectsMissingInstructions() => Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(null!));

    [Fact]
    public void NothingToStoreIsNoChange()
    {
        var instructions = new[] { I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Return) };

        Assert.False(_rewriter.Rewrite(instructions));
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void AnUnreadStoreBecomesAPop()
    {
        var instructions = new[] { I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.StoreLocal, new CilOperand.Index(0)), I(CilOperation.Return) };

        Assert.True(_rewriter.Rewrite(instructions));
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Pop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
        Assert.IsType<CilOperand.None>(instructions[1].Operand);
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadLocalAddress)]
    public void AReadLocalKeepsItsStores(CilOperation read)
    {
        var instructions = new[] { I(CilOperation.StoreLocal, new CilOperand.Index(0)), I(read, new CilOperand.Index(0)), I(CilOperation.Return) };

        Assert.False(_rewriter.Rewrite(instructions));
        Assert.Equal(CilOperation.StoreLocal, instructions[0].Operation);
    }

    [Fact]
    public void OnlyTheUnreadLocalsStoresAreRewritten()
    {
        var instructions = new[]
        {
            I(CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(CilOperation.Return),
        };

        Assert.True(_rewriter.Rewrite(instructions));
        Assert.Equal([CilOperation.Pop, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.Return],
            instructions.Select(static instruction => instruction.Operation));
    }
}
