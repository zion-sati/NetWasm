// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReplaceableFieldClassifierTests
{
    private static bool Classify(CliTypeIdentity type, CliTypeLayoutKind layout = CliTypeLayoutKind.Auto) =>
        new ReplaceableFieldClassifier(new FakeTypes(new TypeDefinitionModel(PairKey, "Fixture", "Pair", false, [], []) { LayoutKind = layout }))
            .Classify(new(FirstKey, type, PairKey));

    [Theory]
    [InlineData("i4", CliValueKind.I4, true)]
    [InlineData("i8", CliValueKind.I8, true)]
    [InlineData("f4", CliValueKind.F4, true)]
    [InlineData("f8", CliValueKind.F8, true)]
    [InlineData("object", CliValueKind.ManagedReference, true)]
    [InlineData("u1", CliValueKind.I4, true)]
    [InlineData("bool", CliValueKind.I4, true)]
    [InlineData("nativeint", CliValueKind.NativeInt, true)]
    [InlineData("nativeuint", CliValueKind.NativeInt, true)]
    [InlineData("byref", CliValueKind.ManagedAddress, false)]
    public void ALocalStandsForAFieldItCanHold(string name, CliValueKind kind, bool expected) =>
        Assert.Equal(expected, Classify(CliTypeIdentity.Primitive(name, kind, isValueType: kind != CliValueKind.ManagedReference)));

    [Fact]
    public void AStructIsHeldWholeAndAnOpenTypeIsNot()
    {
        Assert.True(Classify(Point));
        Assert.True(Classify(CliTypeIdentity.FromStackKind(CliValueKind.V128)));
        Assert.False(Classify(CliTypeIdentity.GenericParameter(false, 0)));
        Assert.False(Classify(CliTypeIdentity.GenericInstantiation(Point, [CliTypeIdentity.GenericParameter(false, 0)])));
    }

    // Its fields can overlap.
    [Fact]
    public void AFieldOfATypeWithExplicitLayoutIsRefused()
    {
        Assert.False(Classify(Int32, CliTypeLayoutKind.Explicit));
        Assert.True(Classify(Int32, CliTypeLayoutKind.Sequential));
    }

    [Fact]
    public void AMissingRepositoryIsRefused() => Assert.Throws<ArgumentNullException>(() => new ReplaceableFieldClassifier(null!));
}
