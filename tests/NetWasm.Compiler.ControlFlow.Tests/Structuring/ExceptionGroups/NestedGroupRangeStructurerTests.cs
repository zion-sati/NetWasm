// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The groups a range names while it is structured.
public sealed class NestedGroupRangeStructurerTests
{
    private readonly RecordingRanges _ranges = new();

    [Fact]
    public void TheGroupsAreNamedOnlyWhileTheRangeIsStructured()
    {
        var state = State();

        var body = new NestedGroupRangeStructurer(_ranges).Structure(state, 1, 5, [DraftOf(Group(Finally(2, 1))), DraftOf(Group(Finally(4, 1)))]);

        Assert.Equal(Code(1).Regions, body.Regions);
        var range = Assert.Single(_ranges.Ranges);
        Assert.Equal((1, 6), (range.Start, range.End));
        Assert.Equal([2, 4], range.Named);
        Assert.Empty(state.ExceptionGroupsByEntry);
    }

    [Fact]
    public void AFailureLeavesNoGroupNamed()
    {
        var state = State();
        _ranges.Structuring = _ => throw new NotSupportedException();

        Assert.Throws<NotSupportedException>(() =>
            new NestedGroupRangeStructurer(_ranges).Structure(state, 1, 5, [DraftOf(Group(Finally(2, 1)))]));

        Assert.Empty(state.ExceptionGroupsByEntry);
    }
}
