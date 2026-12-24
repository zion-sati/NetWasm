// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Blocks.BlockFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class BlockSuccessorFinderTests
{
    private readonly BlockSuccessorFinder _finder = new();

    private int[][] Successors(CutBlocks cut) =>
        [.. _finder.Find(Method([.. cut.Blocks.SelectMany(block => block.Instructions)]), cut).Select(x => x.ToArray())];

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void ATerminatorGoesNowhere(CilOperation operation) =>
        Assert.Empty(Successors(Cut([I(0, operation)]))[0]);

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Leave)]
    public void AJumpGoesToItsTarget(CilOperation operation)
    {
        var successors = Successors(Cut([Jump(0, 2, operation)], [I(1, CilOperation.Return)], [I(2, CilOperation.Return)]));

        Assert.Equal([2], successors[0]);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanSigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    public void AConditionalBranchGoesToItsTargetThenFallsThrough(CilOperation operation)
    {
        var successors = Successors(Cut([Jump(0, 2, operation)], [I(1, CilOperation.Return)], [I(2, CilOperation.Return)]));

        Assert.Equal([2, 1], successors[0]);
    }

    [Fact]
    public void ABranchToTheNextBlockHasOneSuccessor() =>
        Assert.Equal([1], Successors(Cut([Jump(0, 1, CilOperation.BranchIfTrue)], [I(1, CilOperation.Return)]))[0]);

    [Fact]
    public void AnyOtherInstructionFallsThrough() =>
        Assert.Equal([1], Successors(Cut([I(0, CilOperation.Nop)], [I(1, CilOperation.Return)]))[0]);

    [Fact]
    public void FallingOffTheEndIsInvalid()
    {
        var error = Assert.Throws<CompilerException>(() => Successors(Cut([I(0, CilOperation.Nop)])));

        Assert.Equal(DiagnosticCode.InvalidCil, error.Diagnostic.Code);
    }
}
