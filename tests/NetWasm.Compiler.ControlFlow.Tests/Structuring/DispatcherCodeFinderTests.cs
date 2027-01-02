// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class DispatcherCodeFinderTests
{
    private static readonly int[] s_targets = [3, 5, 6, 8];
    private readonly DispatcherCodeFinder _finder = new();

    [Fact]
    public void EveryInputIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("state", () => { _finder.Find(null!, [], 0, null, []); });
        Assert.Throws<ArgumentNullException>("dispatcher", () => { _finder.Find(State(), null!, 0, null, []); });
        Assert.Throws<ArgumentNullException>("allowed", () => { _finder.Find(State(), [], 0, null, null!); });
    }

    // 0 goes to the try at 1, that to 3, and 4 there as well. The try goes on at 3, 5, 6 and 8, which isn't allowed; 5 goes
    // to 7. Only the graph with the catches' ways on has the edge to 5, which the try's catch leaves for.
    [Theory]
    [InlineData("0134", 0, null, "01356")]
    [InlineData("0134", 1, null, "1356")]
    [InlineData("0134", 0, 5, "0136")]
    [InlineData("0134", 4, null, "34")]
    [InlineData("034", 0, null, "0")]
    [InlineData("01357", 0, null, "013567")]
    public void ADispatcherHoldsWhatItReachesAndWhereItsProtectedBlocksGoOn(string dispatcher, int entry, int? stop, string blocks)
    {
        (int, int)[] flow = [(0, 1), (1, 3), (4, 3), (5, 7)];
        var state = new ControlFlowStructuringState(State(flow).Validated) { ContinuationGraph = State([.. flow, (1, 5)]).Graph };
        state.ExceptionGroupsByEntry[1] = new(1, 1, [], [],
            [.. s_targets.Select(static target => new StructuredExceptionContinuationDraft(target, StructuredSequenceDraft.Empty))]);

        Assert.Equal(blocks, string.Concat(_finder.Find(
            state, [.. dispatcher.Select(static block => block - '0')], entry, stop, [0, 1, 2, 3, 4, 5, 6, 7]).Order()));
    }
}
