// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Analysis.StateThreading.Counters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Counters;

public sealed class CountedStateDetectorTests
{
    private static bool Detect(IntegerCode code) => new CountedStateDetector(new CountingStoreFinder()).Detect(code.Zeroed());

    // Local 1 moved on by one.
    private static IntegerCode Counted() => new IntegerCode().Load(1).Ld(1).Op(CilOperation.Add).Store(1);

    [Fact]
    public void AStateThatCountsIsReadLessItsStart()
    {
        Assert.True(Detect(Counted().Load(1).Ld(3).Op(CilOperation.Subtract).Store(0)));
        Assert.True(Detect(Counted().Load(1).Op(CilOperation.Nop).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.Pop)));
    }

    [Fact]
    public void ACounterReadInAnotherWayIsNone()
    {
        Assert.False(Detect(Counted().Load(1).Arg(0).Op(CilOperation.Subtract).Store(0)));
        Assert.False(Detect(Counted().Load(1).Ld(3).Op(CilOperation.Multiply).Store(0)));
        Assert.False(Detect(Counted().Load(1).Store(0)));
        Assert.False(Detect(Counted()));
    }

    // A loop that counts down only moves its counter on.
    [Fact]
    public void NorIsOneThatOnlyCountsDown() =>
        Assert.False(Detect(new IntegerCode().Load(1).Ld(1).Op(CilOperation.Subtract).Store(1).Load(1).Op(CilOperation.Pop)));

    [Fact]
    public void ALocalThatDoesNotCountIsNoState()
    {
        Assert.False(Detect(Counted().Load(0).Ld(3).Op(CilOperation.Subtract).Store(2)));
        Assert.False(Detect(new IntegerCode().Load(1).Ld(3).Op(CilOperation.Subtract).Store(0)));
    }

    [Fact]
    public void RejectsAMissingBody() =>
        Assert.Throws<ArgumentNullException>("body", () => new CountedStateDetector(new CountingStoreFinder()).Detect(null!));
}
