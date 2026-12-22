// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.SwitchChainShapes;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class BranchEntryCounterTests
{
    private readonly BranchEntryCounter _counter = new();

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _counter.Count(null!));

    [Fact]
    public void ABodyWithoutBranchesOrRegionsHasNoEntries() =>
        Assert.Empty(_counter.Count(Body([Instruction(0, CilOperation.Nop, new CilOperand.None()), Instruction(1, CilOperation.Return, new CilOperand.None())])));

    [Fact]
    public void EachBranchToAnOffsetCountsOnceAndOtherOperandsAreIgnored()
    {
        var body = Body([
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(9)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(7)),
        ]);

        var entries = _counter.Count(body);

        Assert.Equal(new Dictionary<int, int> { [7] = 2, [5] = 1 }, entries);
    }

    // A region's boundaries are entries twice over, so no chain may contain one.
    [Fact]
    public void EachRegionBoundaryCountsTwice()
    {
        var body = Body([Instruction(0, CilOperation.Nop, new CilOperand.None())]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 10, 4, 20, 6, null, null)],
        };

        var entries = _counter.Count(body);

        Assert.Equal(new Dictionary<int, int> { [10] = 2, [14] = 2, [20] = 2, [26] = 2 }, entries);
    }

    [Fact]
    public void AFiltersStartCountsTwiceMore()
    {
        var body = Body([Instruction(0, CilOperation.Nop, new CilOperand.None())]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 10, 4, 20, 6, null, 30)],
        };

        Assert.Equal(2, _counter.Count(body)[30]);
    }

    [Fact]
    public void BranchesAndRegionBoundariesToTheSameOffsetAdd()
    {
        var body = Body([Instruction(0, CilOperation.Branch, new CilOperand.BranchTarget(10))]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 10, 4, 20, 6, null, null)],
        };

        Assert.Equal(3, _counter.Count(body)[10]);
    }
}
