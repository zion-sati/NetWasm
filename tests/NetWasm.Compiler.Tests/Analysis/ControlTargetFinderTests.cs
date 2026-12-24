// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// The offsets control reaches other than by falling through: branch targets and where a region's try, handler and filter
// start, not where they end.
public sealed class ControlTargetFinderTests
{
    private readonly ControlTargetFinder _finder = new();

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    [Fact]
    public void ABodyWithNoBranchOrRegionHasNoEntry() =>
        Assert.Empty(_finder.Find(Body(code => code.AssignSpan().ReadSpanLength().Return())));

    [Fact]
    public void ABranchTargetIsAnEntry()
    {
        var body = Body(code => code.Op(CilOperation.Nop).Label("again").Op(CilOperation.Nop).Branch(CilOperation.Branch, "again").Return());

        Assert.Equal([1], _finder.Find(body));
    }

    [Fact]
    public void ARegionsTryAndHandlerStartAreEntriesButNotWhereTheyEnd()
    {
        var body = Body(code => code.AssignSpan().Return()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 10, 3, 20, 7, null, null)],
        };

        Assert.Equal([10, 20], _finder.Find(body).Order());
    }

    [Fact]
    public void AFilterStartIsAnEntryToo()
    {
        var body = Body(code => code.AssignSpan().Return()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 10, 3, 20, 7, null, 15)],
        };

        Assert.Equal([10, 15, 20], _finder.Find(body).Order());
    }
}
