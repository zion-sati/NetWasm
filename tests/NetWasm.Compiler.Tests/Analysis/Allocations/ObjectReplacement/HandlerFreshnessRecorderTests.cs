// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class HandlerFreshnessRecorderTests
{
    // Two nested tries, at 1 to 4 and 2 to 3.
    private static readonly CilMethodBody Nested = Body(new CilBuilder().Return(),
        new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 5, 1, null, null),
        new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 4, 6, 1, null, null));
    private readonly HandlerFreshnessRecorder _recorder = new(new ObjectFreshnessMerger());

    [Theory]
    [InlineData(0, new int[0])]
    [InlineData(1, new[] { 1 })]
    [InlineData(2, new[] { 0, 1 })]
    [InlineData(3, new[] { 0, 1 })]
    [InlineData(4, new[] { 1 })]
    [InlineData(5, new int[0])]
    public void APointsStateReachesTheHandlersOfTheRegionsAroundIt(int offset, int[] regions)
    {
        var states = new ObjectFreshnessStates();

        Assert.Equal(regions.Length > 0, _recorder.Record(Nested, states, offset, [7]));
        Assert.Equal(regions, states.Handlers.Keys.Order());
        Assert.False(_recorder.Record(Nested, states, offset, [7]));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _recorder.Record(null!, new(), 0, []));
        Assert.Throws<ArgumentNullException>(() => _recorder.Record(Nested, null!, 0, []));
    }
}
