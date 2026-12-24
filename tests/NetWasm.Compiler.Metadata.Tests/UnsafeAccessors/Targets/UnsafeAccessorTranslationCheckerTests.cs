// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorTranslationCheckerTests
{
    private static UnsafeAccessorTranslationIssue? Check(UnsafeAccessorMemberKind kind,
        MethodSignature<CliTypeIdentity> signature, string?[] names, int[]? isIn = null, CliTypeIdentity[]? arguments = null) =>
        new UnsafeAccessorTranslationChecker(new SameTypes()).Check(kind, signature,
            new([.. names]) { InParameters = [.. isIn ?? []] }, Accessor(arguments ?? []));

    [Fact]
    public void ATranslatedByReferenceOfAValueTypeIsStoredBackUnlessMarkedIn()
    {
        var signature = Signature(Nothing, Owner, ByRef(Value));

        Assert.Equal(new(UnsafeAccessorFailure.InvalidProgram),
            Check(UnsafeAccessorMemberKind.Method, signature, [null, null, "Value&"]));
        Assert.Null(Check(UnsafeAccessorMemberKind.Method, signature, [null, null, "Value&"], isIn: [1]));
        Assert.Null(Check(UnsafeAccessorMemberKind.Method, signature, [null]));
    }

    // A static member's first parameter only names the owner and is not passed on.
    [Theory]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod)]
    [InlineData(UnsafeAccessorMemberKind.StaticField)]
    public void AStaticMembersOwnerParameterIsNotPassed(UnsafeAccessorMemberKind kind) =>
        Assert.Null(Check(kind, Signature(Nothing, ByRef(Value)), [null, "Value&"]));

    [Fact]
    public void AnArgumentNamedByABareTypeParameterIsInvalid()
    {
        foreach (var parameter in new[] { TypeVariable, ByRef(TypeVariable), CliTypeIdentity.GenericParameter(true, 0) })
        {
            Assert.Equal(new(UnsafeAccessorFailure.InvalidProgram),
                Check(UnsafeAccessorMemberKind.Method, Signature(Nothing, Owner, parameter), [null, null, "T"]));
        }
    }

    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Method, false, false, "class")]
    [InlineData(UnsafeAccessorMemberKind.Field, false, false, "class")]
    [InlineData(UnsafeAccessorMemberKind.Field, true, true, "value")]
    [InlineData(UnsafeAccessorMemberKind.Method, true, true, null)]
    public void ATranslatedByReferenceReceiverThatDesktopGetsWrongIsNotSupported(UnsafeAccessorMemberKind kind,
        bool valueType, bool isIn, string? wrong)
    {
        var receiver = ByRef(valueType ? Value : Owner);
        var signature = Signature(ByRef(Integer), receiver);

        var issue = Check(kind, signature, [null, "Receiver&"], isIn: isIn ? [0] : []);

        if (wrong is null)
        {
            Assert.Null(issue);
            return;
        }
        Assert.Equal(UnsafeAccessorFailure.PlatformNotSupported, issue!.Failure);
        Assert.Contains(wrong == "class" ? "as the object" : "local copy", issue.Undefined, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUntranslatedOrPlainReceiverRuns()
    {
        Assert.Null(Check(UnsafeAccessorMemberKind.Method, Signature(Nothing, ByRef(Owner)), [null]));
        Assert.Null(Check(UnsafeAccessorMemberKind.Method, Signature(Nothing, Owner), [null, "Owner"]));
    }

    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Method, true)]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod, true)]
    [InlineData(UnsafeAccessorMemberKind.Method, false)]
    public void ATranslatedReturnOfATypeParameterMadeAValueTypeIsNotSupported(UnsafeAccessorMemberKind kind, bool valueType)
    {
        var issue = Check(kind, Signature(TypeVariable, Owner), ["T"], arguments: [valueType ? Value : AnyObject]);

        Assert.Equal(valueType, issue is { Failure: UnsafeAccessorFailure.PlatformNotSupported, Undefined: not null });
        Assert.Null(Check(kind, Signature(TypeVariable, Owner), [null], arguments: [Value]));
        Assert.Null(Check(kind, Signature(AnyObject, Owner), ["T"], arguments: [Value]));
        Assert.Null(Check(UnsafeAccessorMemberKind.Field, Signature(TypeVariable, Owner), ["T"], arguments: [Value]));
    }

    [Fact]
    public void TheStackTypeResolverIsRequired() =>
        Assert.Throws<ArgumentNullException>("stackTypes", () => new UnsafeAccessorTranslationChecker(null!));
}
