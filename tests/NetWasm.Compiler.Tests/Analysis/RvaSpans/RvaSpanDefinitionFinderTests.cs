// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// A span local assigned once, from RVA data, at an offset control cannot jump to and no region covers.
public sealed class RvaSpanDefinitionFinderTests
{
    private static readonly IReadOnlySet<int> NoEntries = new HashSet<int>();

    private readonly RvaSpanDefinitionFinder _finder = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var body = Body(code => code.AssignSpan().Return());

        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, NoEntries));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(body, null!));
    }

    [Fact]
    public void ASpanAssignedOnceFromRvaDataIsADefinitionOfItsLocal()
    {
        var found = _finder.Find(Body(code => code.AssignSpan().ReadSpanLength().Return()), NoEntries);

        Assert.Equal([0], found.Keys);
        Assert.Equal(new RvaSpanDefinition(0, 1, Data), found[0]);
    }

    [Fact]
    public void EachLocalAssignedOnceIsADefinitionWithTheIndicesOfItsOwnInstructions()
    {
        var body = Body(code => code.Op(CilOperation.Nop).AssignSpan(1).AssignSpan(0).Return(), Span, Span);

        var found = _finder.Find(body, NoEntries);

        Assert.Equal(new RvaSpanDefinition(1, 2, Data), found[1]);
        Assert.Equal(new RvaSpanDefinition(3, 4, Data), found[0]);
        Assert.Equal(2, found.Count);
    }

    [Fact]
    public void ALocalAssignedTwiceIsNotADefinition() =>
        Assert.Empty(_finder.Find(Body(code => code.AssignSpan().AssignSpan().Return()), NoEntries));

    [Fact]
    public void AStoreOfAnotherValueIsNotADefinition() =>
        Assert.Empty(_finder.Find(Body(code => code.Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 0).Return()), NoEntries));

    [Fact]
    public void AStoreAtAnEntryIsNotADefinition() =>
        Assert.Empty(_finder.Find(Body(code => code.AssignSpan().Return()), new HashSet<int> { 1 }));

    [Fact]
    public void ASpanStoredToALocalOfAnotherTypeIsNotADefinition() =>
        Assert.Empty(_finder.Find(Body(code => code.AssignSpan().Return(), IntType), NoEntries));

    [Theory]
    [InlineData(0, 2, 2, 1, null)]
    [InlineData(5, 1, 1, 2, null)]
    [InlineData(5, 1, 4, 1, 1)]
    public void AStoreInsideAProtectedRegionAHandlerOrAFilterIsNotADefinition(int tryOffset, int tryLength, int handlerOffset, int handlerLength, int? filter)
    {
        var kind = filter is null ? CilExceptionRegionKind.Finally : CilExceptionRegionKind.Filter;
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return()) with
        {
            ExceptionRegions = [new(kind, tryOffset, tryLength, handlerOffset, handlerLength, null, filter)],
        };

        Assert.Empty(_finder.Find(body, NoEntries));
    }

    [Fact]
    public void AStoreOutsideEveryRegionIsStillADefinition()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 10, 2, 20, 2, null, 15)],
        };

        Assert.Single(_finder.Find(body, NoEntries));
    }
}
