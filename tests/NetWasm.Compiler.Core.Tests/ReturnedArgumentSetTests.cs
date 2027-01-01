// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class ReturnedArgumentSetTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly MethodSignatureModel Signature = new(Int32, [CliTypeIdentity.ManagedByReference(Int32)]);

    // The values and the signature follow from the method and the arguments.
    [Fact]
    public void TwoSetsOfTheSameArgumentsAreOne()
    {
        var set = new ReturnedArgumentSet([0, 2], [Int32, Int32], Signature);
        var same = new ReturnedArgumentSet([0, 2], [Int32, Int32, Int32], Signature);

        Assert.True(set.Equals((object)same));
        Assert.Equal(set.GetHashCode(), same.GetHashCode());
        Assert.False(set.Equals((object?)null));
        Assert.False(set.Equals(new ReturnedArgumentSet([0, 1], [Int32, Int32], Signature)));
        Assert.Equal("[returns 0,2]", set.ToString());
        Assert.Equal([Int32, Int32], set.Values);
        Assert.Same(Signature, set.Signature);
    }

    [Fact]
    public void ACopyIsNamedAfterItsArgumentsAndGivesItsMethodBack()
    {
        var method = new MethodInstanceModel(new(new(new("fixture"), 0x06000001), new(new("fixture"), 0x02000001), "M", true, Signature, 1), Int32, [], Signature);
        var copy = method with { Signature = new(Int32, [Int32]), ReturnedArguments = new([0], [Int32, Int32], Signature) };

        Assert.True(copy.IsCopy);
        Assert.False(method.IsCopy);
        Assert.NotEqual(method, copy);
        Assert.EndsWith("[returns 0]", copy.CanonicalName);
        Assert.Equal(method, copy.WithoutKnownArguments());
        Assert.Same(Signature, copy.WithoutKnownArguments().Signature);
        Assert.Same(method, method.WithoutKnownArguments());
    }

    [Fact]
    public void EachArgumentIsReturnedOnceAndInOrder()
    {
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet(default, [Int32], Signature));
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet([], [Int32], Signature));
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet([1, 0], [Int32, Int32], Signature));
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet([1, 1], [Int32, Int32], Signature));
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet([0], default, Signature));
        Assert.Throws<ArgumentException>(() => new ReturnedArgumentSet([0, 1], [Int32], Signature));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentSet([0], [Int32], null!));
    }
}
