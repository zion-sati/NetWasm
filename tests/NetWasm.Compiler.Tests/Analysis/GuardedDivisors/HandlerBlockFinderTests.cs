// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// The blocks inside a handler or a filter, from the exception regions' offsets.
public sealed class HandlerBlockFinderTests
{
    private readonly HandlerBlockFinder _finder = new();

    private static readonly Code[] Finally =
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 11), I(CilOperation.Nop), Branch(CilOperation.Leave, 7), Constant(0),
        Store(CilOperation.StoreArgument, 0), I(CilOperation.EndFinally), Argument(1), Argument(0), I(CilOperation.Divide),
        I(CilOperation.Return), Constant(0), I(CilOperation.Return),
    ];

    private static readonly Code[] Catch =
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 12), I(CilOperation.Nop), Branch(CilOperation.Leave, 8), I(CilOperation.Pop),
        Constant(0), Store(CilOperation.StoreArgument, 0), Branch(CilOperation.Leave, 8), Argument(1), Argument(0),
        I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return),
    ];

    // The handler runs to the end of the body.
    private static readonly Code[] CatchToTheEnd =
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 8), I(CilOperation.Nop), Branch(CilOperation.Leave, 4), Argument(1), Argument(0),
        I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return), I(CilOperation.Pop), Constant(0),
        Store(CilOperation.StoreArgument, 0), Branch(CilOperation.Leave, 4),
    ];

    private static readonly Code[] Filter =
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 15), I(CilOperation.Nop), Branch(CilOperation.Leave, 11), I(CilOperation.Pop),
        Constant(0), Store(CilOperation.StoreArgument, 0), Constant(1), I(CilOperation.EndFilter), I(CilOperation.Pop),
        Branch(CilOperation.Leave, 11), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0),
        I(CilOperation.Return),
    ];

    [Fact]
    public void AFinallyHandlerIsAHandlerBlock() =>
        AssertStarts([4], Finally, new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 4, 3, null, null));

    [Fact]
    public void ACatchHandlerIsAHandlerBlock() =>
        AssertStarts([4], Catch, new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 2, 4, 4, null, null) { CatchTypeIdentity = CaughtType });

    [Fact]
    public void ACatchHandlerThatEndsTheBodyIsAHandlerBlock() =>
        AssertStarts([10], CatchToTheEnd, new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 2, 10, 4, null, null) { CatchTypeIdentity = CaughtType });

    [Fact]
    public void AFilterAndItsHandlerAreHandlerBlocks() =>
        AssertStarts([4, 9], Filter, new CilExceptionRegion(CilExceptionRegionKind.Filter, 2, 2, 9, 2, null, 4));

    [Fact]
    public void TwoRegionsOverTheSameHandlerCountItOnce()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 4, 3, null, null);

        AssertStarts([4], Finally, region, region);
    }

    [Fact]
    public void ABodyWithoutRegionsHasNoHandlerBlocks() => AssertStarts([], Guarded);

    [Fact]
    public void RejectsAMissingGraph() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    private void AssertStarts(int[] expected, Code[] code, params CilExceptionRegion[] regions)
    {
        var graph = Graph(code, regions);

        Assert.Equal(expected, Starts(graph, _finder.Find(graph)));
    }
}
