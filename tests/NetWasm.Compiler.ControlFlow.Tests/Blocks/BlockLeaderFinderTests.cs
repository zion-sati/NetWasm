// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Blocks.BlockFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class BlockLeaderFinderTests
{
    private readonly BlockLeaderFinder _finder = new();

    private int[] Leaders(CilMethodBody body, int end) =>
        [.. _finder.Find(body, end).Select((leader, offset) => (leader, offset)).Where(x => x.leader).Select(x => x.offset)];

    [Fact]
    public void TheFirstInstructionLeads() =>
        Assert.Equal([0], Leaders(Method(I(0, CilOperation.Nop), I(1, CilOperation.Return)), 2));

    [Fact]
    public void ABranchTargetAndTheInstructionAfterTheBranchLead() =>
        Assert.Equal([0, 1, 2], Leaders(Method(Jump(0, 2), I(1, CilOperation.Nop), I(2, CilOperation.Return)), 3));

    [Fact]
    public void ABranchAtTheEndStartsNothingAfterIt() =>
        Assert.Equal([0], Leaders(Method(I(0, CilOperation.Nop), Jump(1, 0)), 2));

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void TheInstructionAfterATerminatorLeads(CilOperation terminator) =>
        Assert.Equal([0, 1], Leaders(Method(I(0, terminator), I(1, CilOperation.Nop), I(2, terminator)), 3));

    [Fact]
    public void EachBoundaryOfAProtectedRegionInsideTheBodyLeads()
    {
        var body = Method([.. Enumerable.Range(0, 9).Select(offset => I(offset, CilOperation.Nop))]) with
        {
            ExceptionRegions = [Filtered(1, 2, 3, 5, 1), Catch(7, 1, 8)],
        };

        Assert.Equal([0, 1, 3, 5, 6, 7, 8], Leaders(body, 9));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(40)]
    public void ATargetOutsideTheBodyIsInvalid(int target)
    {
        var body = Method(Jump(0, target), I(1, CilOperation.Return));

        var error = Assert.Throws<CompilerException>(() => _finder.Find(body, 2));

        Assert.Equal(DiagnosticCode.InvalidCil, error.Diagnostic.Code);
    }

    [Theory]
    [InlineData(50, 60)]
    [InlineData(60, 50)]
    public void TheLowestTargetBeyondTheBodyIsReported(int first, int second)
    {
        var body = Method(Jump(0, first), Jump(1, second), I(2, CilOperation.Return));

        var error = Assert.Throws<CompilerException>(() => _finder.Find(body, 3));

        Assert.Equal(50, error.Diagnostic.IlOffset);
    }

    [Fact]
    public void ATargetInsideAnInstructionIsInvalid()
    {
        var body = Method(new CilInstruction(0, 5, CilOperation.Nop, new CilOperand.None()), Jump(5, 2), I(6, CilOperation.Return));

        var error = Assert.Throws<CompilerException>(() => _finder.Find(body, 7));

        Assert.Equal(2, error.Diagnostic.IlOffset);
    }
}
