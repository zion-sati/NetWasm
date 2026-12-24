// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectFreshnessMergerTests
{
    private const int Stale = ObjectFreshnessStates.Stale;
    private readonly ObjectFreshnessMerger _merger = new();

    [Fact]
    public void TheFirstStateIsKeptAsACopy()
    {
        var states = new Dictionary<int, int[]>();
        int[] state = [0, Stale];

        Assert.True(_merger.Merge(states, 3, state));

        state[0] = 1;
        Assert.Equal([0, Stale], states[3]);
    }

    [Fact]
    public void LocalsTheStatesDisagreeOnAreStale()
    {
        var states = new Dictionary<int, int[]> { [3] = [0, 1, 2, Stale] };

        Assert.True(_merger.Merge(states, 3, [0, 2, Stale, 1]));
        Assert.Equal([0, Stale, Stale, Stale], states[3]);
        Assert.False(_merger.Merge(states, 3, [0, 2, 1, Stale]));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _merger.Merge(null!, 0, []));
        Assert.Throws<ArgumentNullException>(() => _merger.Merge([], 0, null!));
    }
}
