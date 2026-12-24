// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class PromotableAggregateDeciderTests
{
    [Theory]
    [InlineData(8, true)]
    [InlineData(12, true)]
    [InlineData(16, true)]
    [InlineData(4, false)]
    [InlineData(10, false)]
    [InlineData(20, false)]
    public void TakesWholeWordsFromEightToSixteenBytes(int size, bool expected) =>
        Assert.Equal(expected, new PromotableAggregateDecider().Decide(new(Int32, size, 4, [])));

    [Fact]
    public void TakesNoReferences()
    {
        var decider = new PromotableAggregateDecider();

        Assert.False(decider.Decide(new(Int32, 8, 4, [0])));
        Assert.False(decider.Decide(new ValueLayout(Int32, 8, 4, []) { ByReferenceOffsets = [0] }));
    }

    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
}
