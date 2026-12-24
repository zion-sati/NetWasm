// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Liveness;

public sealed class LiveRangeMarkerTests
{
    private static KeyValuePair<int, IReadOnlyList<int>> Read(int variable, params int[] positions) => new(variable, positions);

    private static Dictionary<int, HashSet<int>> Recorded(params int[] positions) =>
        positions.ToDictionary(position => position, _ => new HashSet<int>());

    // 0 → 1 → 2 → 3 and 3 → 1: variable 7 is read at 3 and written at 1, variable 8 read at 2 and 3 and never written.
    [Fact]
    public void ARangeEndsAtAWriteAndGoesRoundALoop()
    {
        var live = Recorded(0, 1, 2, 3);

        new LiveRangeMarker().Mark([[], [0, 3], [1], [2], []], new([null, [new(7, false)], null, [new(7, true)]]),
            [Read(7, 3), Read(8, 2, 3)], live);

        Assert.Equal([[8], [7, 8], [7, 8], [8]], Enumerable.Range(0, 4).Select(position => live[position].Order().ToArray()));
    }

    // Through the node after the last instruction (3), and only recorded positions are marked.
    [Fact]
    public void ARangeGoesThroughTheSharedNode()
    {
        var live = Recorded(0);

        new LiveRangeMarker().Mark([[], [], [3], [0, 1]], new([null, null, [new(5, true)]]), [Read(5, 2)], live);

        Assert.Equal([5], live[0]);
        Assert.Single(live);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var marker = new LiveRangeMarker();
        Assert.Throws<ArgumentNullException>("predecessors", () => marker.Mark(null!, new([]), [], Recorded()));
        Assert.Throws<ArgumentNullException>("touches", () => marker.Mark([], null!, [], Recorded()));
        Assert.Throws<ArgumentNullException>("reads", () => marker.Mark([], new([]), null!, Recorded()));
        Assert.Throws<ArgumentNullException>("liveAfter", () => marker.Mark([], new([]), [], null!));
    }
}
