// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using NetWasm.Compiler.Metadata.PlatformGuards;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

public sealed class GuardedSuccessorResolverTests
{
    private static readonly ImmutableArray<RawCilInstruction> Raw =
    [
        new(0, OpCodes.Nop, null),
        new(1, OpCodes.Brtrue_S, null) { BranchTargets = [0] },
        new(3, OpCodes.Br_S, null) { BranchTargets = [0] },
        new(5, OpCodes.Ret, null),
        new(6, OpCodes.Throw, null),
        new(7, OpCodes.Brfalse_S, null) { BranchTargets = [1] },
    ];

    [Theory]
    [InlineData(0, new[] { 1 })]
    [InlineData(1, new[] { 0, 3 })]
    [InlineData(2, new[] { 0 })]
    [InlineData(3, new int[0])]
    [InlineData(4, new int[0])]
    [InlineData(5, new[] { 1 })]
    public void AnInstructionGoesToItsTargetsAndOnWhereItCan(int index, int[] expected) =>
        Assert.Equal(expected, new GuardedSuccessorResolver().Resolve(Raw, index, ImmutableDictionary<int, int>.Empty).ToArray());

    [Fact]
    public void AProvenBranchGoesOnlyItsProvenWay() =>
        Assert.Equal([3], new GuardedSuccessorResolver()
            .Resolve(Raw, 1, ImmutableDictionary<int, int>.Empty.Add(1, 3)).ToArray());
}
