// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectUseInterruptionDetectorTests
{
    private static readonly ReplaceableAllocation[] Made = [Allocation(0, 0), Allocation(10, 1), Allocation(20, 0)];

    private static bool Detect(params ObjectUse[] uses) => new ObjectUseInterruptionDetector().Detect([.. Made], uses);

    [Fact]
    public void AUseThatEndsBeforeTheNextAllocationIsNotInterrupted()
    {
        Assert.False(Detect());
        Assert.False(Detect(new(2, 9, ObjectUseKind.Write, FirstKey), new(12, 13, ObjectUseKind.Read, FirstKey)));
        // After the last one.
        Assert.False(Detect(new ObjectUse(22, 90, ObjectUseKind.Write, FirstKey)));
    }

    [Fact]
    public void AnAllocationBetweenTheLoadAndTheEndInterruptsTheUse()
    {
        Assert.True(Detect(new(2, 3, ObjectUseKind.Read, FirstKey), new(8, 12, ObjectUseKind.Write, FirstKey)));
        // The address is taken before, and used after.
        Assert.True(Detect(new ObjectUse(18, 19, ObjectUseKind.Address, FirstKey) { End = 23 }));
        Assert.False(Detect(new ObjectUse(18, 19, ObjectUseKind.Address, FirstKey)));
    }

    [Fact]
    public void MissingUsesAreRefused() =>
        Assert.Throws<ArgumentNullException>(() => new ObjectUseInterruptionDetector().Detect([], null!));
}
