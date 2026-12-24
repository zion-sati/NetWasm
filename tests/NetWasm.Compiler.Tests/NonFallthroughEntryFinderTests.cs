// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ValueTypeFieldBodies;

// The offsets control reaches other than by falling through: branch targets, and the bounds of each exception region's
// try, handler and filter.
public sealed class NonFallthroughEntryFinderTests
{
    private readonly NonFallthroughEntryFinder _finder = new();

    [Fact]
    public void ABranchTargetIsAnEntry()
    {
        var body = Body(Method(isStatic: true), [], Load(0, CilOperation.LoadLocal, 0),
            new CilInstruction(1, 2, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            new CilInstruction(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)));

        Assert.Equal([0, 7], _finder.Find(body).Order());
    }

    // A try [10, 20), a handler [30, 40) and a filter at 25: each start, each end and the filter are entries.
    [Fact]
    public void TheBoundsOfAnExceptionRegionAreEntries()
    {
        var body = Body(Method(isStatic: true), [], Load(0, CilOperation.LoadLocal, 0)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Filter, 10, 10, 30, 10, null, 25)],
        };

        Assert.Equal([10, 20, 25, 30, 40], _finder.Find(body).Order());
    }

    [Fact]
    public void ARegionWithNoFilterHasNoFilterEntry()
    {
        var body = Body(Method(isStatic: true), [], Load(0, CilOperation.LoadLocal, 0)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 6, 12, 3, null, null)],
        };

        Assert.Equal([4, 10, 12, 15], _finder.Find(body).Order());
    }

    [Fact]
    public void ABodyThatOnlyFallsThroughHasNoEntries()
    {
        var body = Body(Method(isStatic: true), [], Load(0, CilOperation.LoadLocal, 0), FieldLoad(1));

        Assert.Empty(_finder.Find(body));
    }
}
