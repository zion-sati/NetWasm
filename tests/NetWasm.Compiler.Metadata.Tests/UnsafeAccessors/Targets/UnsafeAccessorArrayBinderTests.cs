// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorArrayBinderTests
{
    private static UnsafeAccessorBinding Bind(UnsafeAccessorMemberKind kind, CliTypeIdentity array,
        params CliTypeIdentity[] parameters) => new UnsafeAccessorArrayBinder(new SameTypes(), new FailureKinds())
        .Bind(kind, array, Signature(array, parameters), Accessor());

    private static string Failure(UnsafeAccessorBinding binding) =>
        Assert.IsType<UnsafeAccessorBinding.Failure>(binding).ExceptionConstructor.Definition.Name;

    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Field, "MissingField")]
    [InlineData(UnsafeAccessorMemberKind.StaticField, "MissingField")]
    [InlineData(UnsafeAccessorMemberKind.Method, "MissingMethod")]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod, "MissingMethod")]
    public void AnArrayIntroducesNoMember(UnsafeAccessorMemberKind kind, string failure) =>
        Assert.Equal(failure, Failure(Bind(kind, CliTypeIdentity.SzArray(Integer), Integer)));

    // One length for each level of a jagged array from the first.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void AJaggedArrayTakesALengthForEachLevelItFills(int lengths, bool constructs)
    {
        var binding = Bind(UnsafeAccessorMemberKind.Constructor, CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Integer)),
            [.. Enumerable.Repeat(Integer, lengths)]);

        Assert.Equal(constructs, binding is UnsafeAccessorBinding.ArrayConstructor);
        if (constructs) Assert.Equal(lengths, ((UnsafeAccessorBinding.ArrayConstructor)binding).ArgumentCount);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void AMultidimensionalArrayTakesEachLengthOrEachBoundAndLength(int arguments, bool constructs) =>
        Assert.Equal(constructs, Bind(UnsafeAccessorMemberKind.Constructor, CliTypeIdentity.Array(Integer, 2),
            [.. Enumerable.Repeat(Integer, arguments)]) is UnsafeAccessorBinding.ArrayConstructor);

    [Fact]
    public void ALengthIsAnInt32UnderAnyModifiers()
    {
        var modified = CliTypeIdentity.Modified(Integer, Owner, isRequired: false);
        var array = CliTypeIdentity.SzArray(Integer);

        Assert.IsType<UnsafeAccessorBinding.ArrayConstructor>(Bind(UnsafeAccessorMemberKind.Constructor, array, modified));
        Assert.Equal("MissingMethod", Failure(Bind(UnsafeAccessorMemberKind.Constructor, array, Owner)));
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("stackTypes", () => new UnsafeAccessorArrayBinder(null!, new FailureKinds()));
        Assert.Throws<ArgumentNullException>("failures", () => new UnsafeAccessorArrayBinder(new SameTypes(), null!));
    }
}
