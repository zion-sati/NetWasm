// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ContinuationCodeFinderTests
{
    private readonly ContinuationCodeFinder _finder = new();

    [Fact]
    public void EveryInputIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("state", () => { _finder.Find(null!, [], []); });
        Assert.Throws<ArgumentNullException>("entries", () => { _finder.Find(State(), null!, []); });
        Assert.Throws<ArgumentNullException>("allowed", () => { _finder.Find(State(), [], null!); });
    }

    [Theory]
    [InlineData(new[] { 0 }, new[] { 0, 1, 2 })]
    [InlineData(new[] { 0, 5 }, new[] { 0, 1, 2, 5, 6 })]
    [InlineData(new[] { 8 }, new int[0])]
    public void TheCodeIsWhatTheEntriesReachInTheAllowedBlocks(int[] entries, int[] code) =>
        Assert.Equal(code, _finder.Find(State([(0, 1), (1, 2), (2, 0), (2, 7), (5, 6)]), entries, [0, 1, 2, 3, 5, 6]).Order());

    // The block at 1 is a try whose body goes on at 2 and whose catch leaves for 4 or 7, which isn't allowed.
    [Theory]
    [InlineData(true, new[] { 0, 1, 2, 4, 5 })]
    [InlineData(false, new[] { 0, 1, 2 })]
    public void AProtectedBlockGoesOnWhereItsCatchesDo(bool isTry, int[] code)
    {
        var state = State([(0, 1), (1, 2), (4, 5)]);
        if (isTry)
        {
            state.ExceptionGroupsByEntry[1] = new(1, 1, [], [], [
                new StructuredExceptionContinuationDraft(2, StructuredSequenceDraft.Empty),
                new StructuredExceptionContinuationDraft(4, StructuredSequenceDraft.Empty),
                new StructuredExceptionContinuationDraft(7, StructuredSequenceDraft.Empty),
            ]);
        }

        Assert.Equal(code, _finder.Find(state, [0], [0, 1, 2, 3, 4, 5]).Order());
    }
}
