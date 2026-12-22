// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncPointFinderTests
{
    private readonly RuntimeAsyncPointFinder _finder = new();

    [Fact]
    public void MakesAPointOfALoopThatHoldsAnAwaitOnly()
    {
        var body = Body((CilOperation.Nop, null), (CilOperation.Nop, null), Branch(0), (CilOperation.Nop, null),
            Branch(3), (CilOperation.Return, null));

        var point = Assert.Single(_finder.Find(body, [Site(1, 1)]));

        Assert.Equal((0, 2, false, 0), (point.Start, point.End, point.IsProtected, point.Head));
    }

    [Fact]
    public void MakesAPointOfAProtectedBlockThatHoldsAnAwait()
    {
        var body = Body([.. Enumerable.Range(0, 6)
                .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))],
            Region(CilExceptionRegionKind.Finally, 0, 3, 3, 1),
            Region(CilExceptionRegionKind.Finally, 0, 2, 4, 1),
            Region(CilExceptionRegionKind.Finally, 4, 1, 5, 1));

        var point = Assert.Single(_finder.Find(body, [Site(1, 1)]));

        Assert.Equal((0, 2, true, 0), (point.Start, point.End, point.IsProtected, point.Head));
    }

    [Fact]
    public void WidensAPointToTheLastBranchBackToIt()
    {
        var body = Body((CilOperation.Nop, null), Branch(0), (CilOperation.Nop, null), Branch(0),
            (CilOperation.Return, null));

        var point = Assert.Single(_finder.Find(body, [Site(1, 2)]));

        Assert.Equal((0, 3), (point.Start, point.End));
    }

    // Two loops entered by a branch to one place keep their starts.
    [Fact]
    public void KeepsStartsAsHeadsWhereLoopsShareAHead()
    {
        var body = Body((CilOperation.Branch, new CilOperand.BranchTarget(2)), (CilOperation.Nop, null),
            (CilOperation.Nop, null), (CilOperation.Nop, null), Branch(1), Branch(2), (CilOperation.Return, null));

        var points = _finder.Find(body, [Site(1, 3)]);

        Assert.Equal([1, 2], points.Select(point => point.Head).Order());
    }

    private static (CilOperation, CilOperand?) Branch(int target) =>
        (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target));
}
