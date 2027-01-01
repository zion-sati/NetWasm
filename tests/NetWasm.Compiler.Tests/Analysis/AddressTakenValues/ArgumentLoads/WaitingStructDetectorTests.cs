// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using Xunit;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class WaitingStructDetectorTests
{
    // A branch on one value, one on two, one on none, and a call.
    [Fact]
    public void AStructWaitsAtABranchOrACallThatLeavesItThere()
    {
        Assert.True(Detect(new CilBuilder().Load(0).Chosen().Call(Take).Return()));
        Assert.True(Detect(new CilBuilder().Argument(0).Constant(1).Constant(2).Branch(CilOperation.BranchIfEqual, "end").Op(CilOperation.Nop).Label("end").Constant(1).Call(Take).Return()));
        Assert.True(Detect(new CilBuilder().Load(0).Branch(CilOperation.Branch, "end").Label("end").Constant(1).Call(Take).Return()));
        Assert.True(Detect(new CilBuilder().Constant(1).Op(CilOperation.Pop).Load(0).Call(Make).Call(Take).Return()));
        Assert.True(Detect(new CilBuilder().Load(0).Load(1).Op(CilOperation.Pop).Call(Make).Call(Take).Return()));
    }

    [Fact]
    public void NoStructWaitsInOtherCode()
    {
        Assert.False(Detect(new CilBuilder().Load(0).Constant(1).Call(Take).Return()));
        Assert.False(Detect(new CilBuilder().Load(0).Op(CilOperation.Pop).Call(Make).Op(CilOperation.Pop).Return()));
        Assert.False(Detect(new CilBuilder().Constant(1).Call(Make).Op(CilOperation.Add).Op(CilOperation.Pop).Return()));
        // An instruction whose effect is not known.
        Assert.False(Detect(new CilBuilder().Load(0).Op(CilOperation.Return).Call(Make).Op(CilOperation.Pop).Return()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new WaitingStructDetector(null!));
        Assert.Throws<ArgumentNullException>(() => new WaitingStructDetector(SlotTypes).Detect(null!));
    }

    private static bool Detect(CilBuilder code) => new WaitingStructDetector(SlotTypes).Detect(Passing(code));
}
