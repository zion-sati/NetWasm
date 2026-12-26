// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class MemberMethodSupportCheckerTests
{
    private readonly ExecutionPlannerFixture _f = new();

    private bool Check(MethodInstanceModel method, bool parameters = true, bool constructible = true, bool receiver = true, bool result = true) =>
        new MemberMethodSupportChecker(
            _f, _f, new TypeAnswers(parameters), new TypeAnswers(constructible), new TypeAnswers(receiver), new TypeAnswers(result)).Check(method);

    [Fact]
    public void AnOrdinaryInstanceMethodOfASupportedReceiverIsSupported() =>
        Assert.True(Check(_f.Method(1, "Run")));

    [Fact]
    public void ATypeInitializerIsNotSupported() =>
        Assert.False(Check(_f.Method(1, ".cctor", isStatic: true)));

    [Fact]
    public void AnIntrinsicIsNotSupported()
    {
        var method = _f.Method(1, "Run");
        _f.Intrinsics.Add(method.Definition.Key, RuntimeIntrinsic.MemberExecuteMethod);

        Assert.False(Check(method));
    }

    [Fact]
    public void AMethodOfADelegateTypeIsNotSupported()
    {
        var delegateType = Type("Callback");
        _f.Delegates.Add(delegateType);

        Assert.False(Check(_f.Method(1, "Run", delegateType)));
    }

    [Fact]
    public void AMethodWithAnUnsupportedParameterIsNotSupported() =>
        Assert.False(Check(_f.Method(1, "Run", parameters: [Scalar]), parameters: false));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AConstructorIsSupportedWhenItsTypeIsConstructible(bool constructible) =>
        Assert.Equal(constructible, Check(_f.Method(1, ".ctor", result: Void_), constructible: constructible, receiver: false, result: false));

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void AnAbstractMethodNeedsToBeVirtual(bool isAbstract, bool isVirtual, bool supported) =>
        Assert.Equal(supported, Check(_f.Method(1, "Run", isAbstract: isAbstract, isVirtual: isVirtual)));

    [Fact]
    public void AStaticMethodNeedsNoSupportedReceiver() =>
        Assert.True(Check(_f.Method(1, "Run", isStatic: true), receiver: false));

    [Fact]
    public void AnInstanceMethodNeedsASupportedReceiver() =>
        Assert.False(Check(_f.Method(1, "Run"), receiver: false));

    [Fact]
    public void AMethodThatReturnsNothingNeedsNoSupportedResult() =>
        Assert.True(Check(_f.Method(1, "Run", result: Void_), result: false));

    [Fact]
    public void AMethodThatReturnsSomethingNeedsASupportedResult() =>
        Assert.False(Check(_f.Method(1, "Run"), result: false));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var answer = new TypeAnswers(true);

        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(null!, _f, answer, answer, answer, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(_f, null!, answer, answer, answer, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(_f, _f, null!, answer, answer, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(_f, _f, answer, null!, answer, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(_f, _f, answer, answer, null!, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberMethodSupportChecker(_f, _f, answer, answer, answer, null!));
    }

    private static CliTypeIdentity Void_ => MemberExecutionFixtures.Void;
}

public sealed class MemberFieldSupportCheckerTests
{
    private static bool Check(FieldInstanceModel field, bool owner = true, bool result = true) =>
        new MemberFieldSupportChecker(new TypeAnswers(owner), new TypeAnswers(result)).Check(field);

    [Fact]
    public void AnInstanceFieldOfASupportedOwnerAndTypeIsSupported() =>
        Assert.True(Check(MemberExecutionFixtures.Field(isStatic: false)));

    [Fact]
    public void AnInstanceFieldOfAnUnsupportedOwnerIsNotSupported() =>
        Assert.False(Check(MemberExecutionFixtures.Field(isStatic: false), owner: false));

    [Fact]
    public void AStaticFieldNeedsNoSupportedOwner() =>
        Assert.True(Check(MemberExecutionFixtures.Field(isStatic: true), owner: false));

    [Fact]
    public void AStaticLiteralIsNotSupported() =>
        Assert.False(Check(MemberExecutionFixtures.Field(isStatic: true, isLiteral: true)));

    [Fact]
    public void AStaticFieldOfATypeWithGenericParametersIsNotSupported() =>
        Assert.False(Check(MemberExecutionFixtures.Field(isStatic: true, owner: MemberExecutionFixtures.OpenGeneric("Box`1", valueType: false))));

    [Fact]
    public void AFieldOfAnUnsupportedTypeIsNotSupported() =>
        Assert.False(Check(MemberExecutionFixtures.Field(isStatic: false), result: false));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var answer = new TypeAnswers(true);

        Assert.Throws<ArgumentNullException>(() => new MemberFieldSupportChecker(null!, answer));
        Assert.Throws<ArgumentNullException>(() => new MemberFieldSupportChecker(answer, null!));
    }
}
