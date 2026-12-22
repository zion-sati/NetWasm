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

public sealed class VariableTouchesTests
{
    // 0: a write of 1 then a read of it; 1: a read of 1 then a write; 2: nothing; 3: the node after the last instruction.
    private static readonly VariableTouches Touches = new([[new(1, false), new(1, true)], [new(1, true), new(1, false)], null]);

    [Theory]
    [InlineData(0, 1, false, true)]
    [InlineData(1, 1, true, false)]
    [InlineData(0, 2, false, false)]
    [InlineData(0, 2, true, true)]
    [InlineData(2, 1, true, true)]
    [InlineData(3, 1, true, true)]
    [InlineData(3, 1, false, false)]
    public void TheLastTouchDecides(int position, int variable, bool after, bool before) =>
        Assert.Equal(before, Touches.LiveBefore(position, variable, after));

    [Fact]
    public void AReadThatNoLaterTouchWritesIsExposedOnceForEachInstruction()
    {
        var reads = new ExposedReadFinder().Find(new([[new(1, false), new(1, true)], [new(1, true), new(1, false)], null,
            [new(1, true), new(1, true), new(4, true)]]));

        Assert.Equal([1, 4], reads.Keys);
        Assert.Equal([0, 3], reads[1]);
        Assert.Equal([3], reads[4]);
    }

    [Fact]
    public void TouchesAreRequired() => Assert.Throws<ArgumentNullException>("touches", () => new ExposedReadFinder().Find(null!));
}
