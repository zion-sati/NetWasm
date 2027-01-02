// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes;

public sealed class LastingCallClassifierTests
{
    private static readonly EntityKey Intrinsic = new(new("lasting-calls"), 0x06000001);
    private static readonly EntityKey Method = new(new("lasting-calls"), 0x06000002);

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void AnIntrinsicIsNoCallAndAnotherMethodIs(CilOperation operation)
    {
        Assert.False(Calls(operation, Intrinsic));
        Assert.True(Calls(operation, Method));
    }

    [Fact]
    public void AnotherCallingInstructionCallsWhateverItNames() =>
        Assert.True(Calls(CilOperation.NewObject, Intrinsic));

    [Fact]
    public void WhatDoesNotCallDoesNotLast() =>
        Assert.False(Calls(CilOperation.LoadFunction, Method));

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new LastingCallClassifier(null!, new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new LastingCallClassifier(CallingInstructionClassifier.Instance, null!));
    }

    private static bool Calls(CilOperation operation, EntityKey method) =>
        new LastingCallClassifier(CallingInstructionClassifier.Instance, new Intrinsics())
            .Calls(new(0, 1, operation, new CilOperand.Entity(method)));

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.StringLength;
            return method == Intrinsic;
        }
    }
}
