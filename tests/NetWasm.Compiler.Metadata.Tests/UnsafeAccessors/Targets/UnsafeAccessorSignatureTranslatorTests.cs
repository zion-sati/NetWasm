// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorSignatureTranslatorTests
{
    private static readonly Dictionary<string, UnsafeAccessorNamedType> Named = new()
    {
        ["class"] = new(Owner),
        ["value"] = new(Value),
        ["byref"] = new(ByRef(Owner)),
        ["pointer"] = new(CliTypeIdentity.UnmanagedPointer(Owner)),
        ["absent"] = UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.TypeLoad),
    };

    private static (UnsafeAccessorFailure? Failure, CliTypeIdentity[] Types) Translate(string?[] names,
        CliTypeIdentity result, CliTypeIdentity[] parameters, params UnsafeAccessorUnreadableTypeName[] unreadable)
    {
        var failure = new UnsafeAccessorSignatureTranslator(new Names()).Translate(Signature(result, parameters),
            new([.. names]) { UnreadableNames = [.. unreadable] }, new(Home), out var translated);
        return (failure, [translated.ReturnType, .. translated.ParameterTypes]);
    }

    [Fact]
    public void EachNamedPositionStandsForItsType()
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(Nothing);

        var (failure, types) = Translate(["class", null, "byref", "pointer", "class"], AnyObject,
            [Integer, ByRef(AnyObject), pointer, AnyObject, Integer]);

        Assert.Null(failure);
        Assert.Equal([Owner, Integer, ByRef(Owner), CliTypeIdentity.UnmanagedPointer(Owner), Owner, Integer], types);
    }

    [Theory]
    [InlineData("absent", nameof(UnsafeAccessorFailure.TypeLoad))]
    [InlineData("value", nameof(UnsafeAccessorFailure.NotSupported))]
    public void ANameThatDoesNotLoadOrNamesAValueTypeFails(string name, string expected) =>
        Assert.Equal(Enum.Parse<UnsafeAccessorFailure>(expected), Translate([name], AnyObject, []).Failure);

    [Fact]
    public void APositionBeyondTheSignatureFails() => Assert.Equal(UnsafeAccessorFailure.BadImageFormat,
        Translate([null, null, "class"], Nothing, [AnyObject]).Failure);

    [Theory]
    [InlineData("class", "int")]
    [InlineData("byref", "object")]
    [InlineData("byref", "byref int")]
    [InlineData("pointer", "object")]
    [InlineData("pointer", "int pointer")]
    public void APositionNotDeclaredAsItsNameRequiresFails(string name, string declared)
    {
        var type = declared switch
        {
            "int" => Integer,
            "object" => AnyObject,
            "byref int" => ByRef(Integer),
            _ => CliTypeIdentity.UnmanagedPointer(Integer),
        };

        Assert.Equal(UnsafeAccessorFailure.BadImageFormat, Translate([null, name], Nothing, [type]).Failure);
    }

    [Fact]
    public void ATranslatedReturnValueIsNoByReference() => Assert.Equal(UnsafeAccessorFailure.NotSupported,
        Translate(["class"], ByRef(AnyObject), []).Failure);

    [Theory]
    [InlineData(UnsafeAccessorTypeNameError.Overflow, nameof(UnsafeAccessorFailure.Overflow))]
    [InlineData(UnsafeAccessorTypeNameError.InvalidBlob, nameof(UnsafeAccessorFailure.AttributeBlobFormat))]
    public void AnUnreadableNameFailsInItsPositionsOrder(UnsafeAccessorTypeNameError error, string expected)
    {
        Assert.Equal(Enum.Parse<UnsafeAccessorFailure>(expected), Translate([null], Nothing, [AnyObject], new UnsafeAccessorUnreadableTypeName(1, error)).Failure);
        Assert.Equal(UnsafeAccessorFailure.TypeLoad,
            Translate(["absent"], AnyObject, [AnyObject], new UnsafeAccessorUnreadableTypeName(1, error)).Failure);
    }

    [Fact]
    public void TheNameResolverIsRequired() =>
        Assert.Throws<ArgumentNullException>("typeNames", () => new UnsafeAccessorSignatureTranslator(null!));

    private sealed class Names : IUnsafeAccessorTypeNameResolver
    {
        public UnsafeAccessorNamedType Resolve(string typeName, UnsafeAccessorTypeNameScope scope) => Named[typeName];
    }
}
