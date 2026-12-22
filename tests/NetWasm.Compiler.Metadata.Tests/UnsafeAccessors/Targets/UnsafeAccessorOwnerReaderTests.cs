// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorOwnerReaderTests
{
    private static UnsafeAccessorOwner Read(UnsafeAccessorMemberKind kind, MethodSignature<CliTypeIdentity> signature,
        string? name = null, int arity = 0) => new UnsafeAccessorOwnerReader()
        .Read(kind, new((int)kind, name, name is not null, false), signature, arity);

    [Fact]
    public void AConstructorsOwnerIsItsResultAndAMembersItsFirstParameter()
    {
        var constructor = Read(UnsafeAccessorMemberKind.Constructor, Signature(Owner, Integer));
        var method = Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, ByRef(Value)));

        Assert.Equal(new UnsafeAccessorOwner(Owner, Owner), constructor);
        Assert.Equal(new UnsafeAccessorOwner(ByRef(Value), Value), method);
        Assert.Null(Read(UnsafeAccessorMemberKind.StaticField, Signature(ByRef(Integer), Owner)).Failure);
    }

    [Theory]
    [InlineData("void result")]
    [InlineData("byref result")]
    [InlineData("named")]
    public void AConstructorReturningNoObjectOrGivenANameIsMalformed(string shape)
    {
        var result = shape switch { "void result" => Nothing, "byref result" => ByRef(Owner), _ => Owner };

        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Constructor, Signature(result), shape == "named" ? "x" : null).Failure);
    }

    [Fact]
    public void AMemberWithNoFirstParameterAndAFieldOfAnotherShapeAreMalformed()
    {
        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Method, Signature(Nothing)).Failure);
        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Field, Signature(ByRef(Integer), Owner, Integer)).Failure);
        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.StaticField, Signature(Integer, Owner)).Failure);
    }

    [Fact]
    public void ATypeParameterHasNoConstructorAndOwnsNoMember()
    {
        Assert.Equal(UnsafeAccessorFailure.MissingMethod,
            Read(UnsafeAccessorMemberKind.Constructor, Signature(TypeVariable)).Failure);
        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, TypeVariable)).Failure);
    }

    [Fact]
    public void ShapesThatIntroduceNoMemberAreMalformed()
    {
        foreach (var owner in new[] { CliTypeIdentity.UnmanagedPointer(Owner), ByRef(ByRef(Owner)), Nothing })
        {
            Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
                Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, owner)).Failure);
        }
    }

    [Fact]
    public void AnOwnerNamingATypeParameterBeyondTheAccessorsIsMalformed()
    {
        var beyond = CliTypeIdentity.GenericInstantiation(Owner, [CliTypeIdentity.GenericParameter(false, 1)]);

        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, beyond), arity: 1).Failure);
        Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
            Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, CliTypeIdentity.SzArray(beyond)), arity: 1).Failure);
        Assert.Null(Read(UnsafeAccessorMemberKind.Method, Signature(Nothing, beyond), arity: 2).Failure);
    }
}
