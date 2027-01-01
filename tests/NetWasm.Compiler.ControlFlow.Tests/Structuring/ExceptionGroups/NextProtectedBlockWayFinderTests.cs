// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

public sealed class NextProtectedBlockWayFinderTests
{
    private readonly NextProtectedBlockWayFinder _finder = new();

    [Fact]
    public void EveryInputIsNeeded()
    {
        var graph = State().Graph;
        Assert.Throws<ArgumentNullException>("graph", () => { _finder.Find(null!, [], 0, 8, []); });
        Assert.Throws<ArgumentNullException>("entries", () => { _finder.Find(graph, null!, 0, 8, []); });
        Assert.Throws<ArgumentNullException>("stops", () => { _finder.Find(graph, [], 0, 8, null!); });
    }

    // 0 goes on by 2 to the try at 3, or by 6 past it to the return at 8.
    [Theory]
    [InlineData(0, 3, null, true)]
    [InlineData(3, 3, null, true)]
    [InlineData(0, 3, 2, false)]
    [InlineData(6, 3, null, false)]
    [InlineData(0, 8, null, false)]
    public void AWayLeadsToTheProtectedBlockAtTheBoundary(int entry, int boundary, int? stop, bool leads)
    {
        var graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [CliValueKind.I4],
            I(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(6, CilOperation.Nop),
            I(7, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 3, 1, 4, 2, TypeKey, null)],
        });
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.Equal(leads ? [Block(entry)] : [], _finder.Find(graph, [Block(entry)], 0, boundary, stop is int left ? [Block(left)] : []));
    }
}
