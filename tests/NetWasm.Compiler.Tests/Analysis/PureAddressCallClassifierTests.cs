// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Unsafe's address arithmetic is pure, as is what the classifier it adds to calls pure; an intrinsic that writes memory or
// looks at an object is not, nor is a method that is no intrinsic.
public sealed class PureAddressCallClassifierTests
{
    private static readonly AssemblyIdentity Fixture = new("fixture");
    private static readonly MethodInstanceModel Callee = Method();

    [Theory]
    [InlineData(RuntimeIntrinsic.UnsafeAdd, true)]
    [InlineData(RuntimeIntrinsic.UnsafeAddByteOffset, true)]
    [InlineData(RuntimeIntrinsic.UnsafeByteOffset, true)]
    [InlineData(RuntimeIntrinsic.UnsafeAs, true)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRef, true)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRefManaged, true)]
    [InlineData(RuntimeIntrinsic.UnsafeNullRef, true)]
    [InlineData(RuntimeIntrinsic.UnsafeIsAddressGreaterThan, true)]
    [InlineData(RuntimeIntrinsic.UnsafeSizeOf, true)]
    [InlineData(RuntimeIntrinsic.UnsafeUnbox, false)]
    [InlineData(RuntimeIntrinsic.UnsafeObjectAs, false)]
    [InlineData(null, false)]
    public void OnlyAddressArithmeticIsPure(RuntimeIntrinsic? intrinsic, bool pure) =>
        Assert.Equal(pure, new PureAddressCallClassifier(new Fixed(false), new Registry(intrinsic)).IsPure(Callee));

    [Fact]
    public void WhatTheOtherClassifierCallsPureIsPure() =>
        Assert.True(new PureAddressCallClassifier(new Fixed(true), new Registry(null)).IsPure(Callee));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PureAddressCallClassifier(null!, new Registry(null)));
        Assert.Throws<ArgumentNullException>(() => new PureAddressCallClassifier(new Fixed(false), null!));
        Assert.Throws<ArgumentNullException>(() => new PureAddressCallClassifier(new Fixed(false), new Registry(null)).IsPure(null!));
    }

    private static MethodInstanceModel Method()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4);
        return new(new(new(Fixture, 0x06000001), new(Fixture, 0x02000001), "Add", true, signature, 1),
            CliTypeIdentity.Named(Fixture, "Fixture", "Unsafe", false), [], signature);
    }

    private sealed class Fixed(bool pure) : IPureMathCallClassifier
    {
        public bool IsPure(MethodInstanceModel method) => pure;
    }

    private sealed class Registry(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known.GetValueOrDefault();
            return known is not null;
        }
    }
}
