// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorMemberBinderTests
{
    private static readonly MethodDefinitionModel Method = new(new(Home, 0x06000004), new(Home, 0x02000001), "Target", false,
        MethodSignatureModel.Create(CliValueKind.Void), 1);

    private static UnsafeAccessorBinding Bind(UnsafeAccessorMemberMatch match, UnsafeAccessorMemberKind kind) =>
        new UnsafeAccessorMemberBinder(new SameTypes()).Bind(match, kind, Owner, Accessor());

    [Fact]
    public void AFoundMethodIsCalledOrConstructed()
    {
        var call = Assert.IsType<UnsafeAccessorBinding.Method>(
            Bind(new UnsafeAccessorMemberMatch.Method(Method), UnsafeAccessorMemberKind.Method));
        var constructor = Assert.IsType<UnsafeAccessorBinding.Constructor>(
            Bind(new UnsafeAccessorMemberMatch.Method(Method), UnsafeAccessorMemberKind.Constructor));

        Assert.Same(Method, call.Target.Definition);
        Assert.Equal(Owner, constructor.Target.DeclaringType);
    }

    [Fact]
    public void AFoundFieldIsAccessedOnTheClosedOwner()
    {
        var field = new FieldDefinitionModel(new(Home, 0x04000001), new(Home, 0x02000001), "cached", CliValueKind.I4, false)
        { SignatureType = Integer };

        var bound = Assert.IsType<UnsafeAccessorBinding.Field>(
            Bind(new UnsafeAccessorMemberMatch.Field(field), UnsafeAccessorMemberKind.Field));

        Assert.Same(field, bound.Target.Definition);
        Assert.Equal(Owner, bound.Target.DeclaringType);
    }

    [Fact]
    public void AnyOtherResultIsRejected() => Assert.Throws<InvalidOperationException>(
        () => Bind(new UnsafeAccessorMemberMatch.Failure(UnsafeAccessorFailure.MissingMethod), UnsafeAccessorMemberKind.Method));

    [Fact]
    public void TheStackTypeResolverIsRequired() =>
        Assert.Throws<ArgumentNullException>("stackTypes", () => new UnsafeAccessorMemberBinder(null!));
}
