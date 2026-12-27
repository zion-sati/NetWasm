// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class CopyPlaceFinderTests
{
    private static readonly CopyPlaceFinder Places = new();

    // Blocks: 0 before, 1 and 2 the outer try with 3 and 4 an inner one, 5 the inner handler, 6 the outer's, 7 after.
    private static CilMethodBody Nested(params string[] regions) => new IntegerCode()
        .Arg(0).Go(CilOperation.BranchIfTrue, "end")
        .Label("outer").Arg(0).Go(CilOperation.BranchIfTrue, "more").Label("more").Op(CilOperation.Nop)
        .Label("inner").Go(CilOperation.Branch, "last").Label("last").Go(CilOperation.Leave, "end")
        .Label("inner finally").Op(CilOperation.EndFinally)
        .Label("outer finally").Op(CilOperation.EndFinally)
        .Label("end").Ld(0).Op(CilOperation.Return)
        .Body([CliValueKind.I4], code => [.. regions.Select(region => region == "inner"
            ? Region(code["inner"], code["inner finally"], code["outer finally"])
            : Region(code["outer"], code["outer finally"], code["end"]))]);

    private static CilExceptionRegion Region(int start, int handler, int end) =>
        new(CilExceptionRegionKind.Finally, start, handler - start, handler, end - handler, null, null);

    [Theory]
    [InlineData("inner", "outer")]
    [InlineData("outer", "inner")]
    public void ACopyFollowsTheLastBlockInTheSameParts(params string[] regions) =>
        Assert.Equal([null, 1, 2, 4, 4, 5, 6, null], Places.Find(StateMachines.Graph(Nested(regions))));

    [Fact]
    public void OnlyTheFirstBlockOfARegionAndItsHandlerAreBound()
    {
        var bound = new RegionBoundBlockFinder().Find(StateMachines.Graph(Nested("inner", "outer")));

        Assert.Equal([true, true, true, true, false, true, true, false], bound);
    }

    [Fact]
    public void TheLastBlockOfAMethodCanEndAProtectedOne()
    {
        var body = new IntegerCode().Label("finally").Op(CilOperation.EndFinally).Label("try").Op(CilOperation.Nop).Go(CilOperation.Branch, "try")
            .Body([CliValueKind.I4], code => [new(CilExceptionRegionKind.Finally, code["try"], 2, code["finally"], 1, null, null)]);

        Assert.Equal([0, 1], Places.Find(StateMachines.Graph(body)));
        Assert.Throws<ArgumentNullException>(() => Places.Find(null!));
        Assert.Throws<ArgumentNullException>(() => new StateLayoutPlanner(null!));
    }
}
