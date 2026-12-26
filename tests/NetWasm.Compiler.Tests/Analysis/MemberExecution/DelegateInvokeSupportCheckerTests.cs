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

public sealed class DelegateInvokeSupportCheckerTests
{
    private static readonly CliTypeIdentity Callback = Type("Callback");
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    private readonly ExecutionPlannerFixture _f = new();
    private int _row;

    public DelegateInvokeSupportCheckerTests() => _f.Delegates.Add(Callback);

    private bool Check(string name = "Invoke", CliTypeIdentity? owner = null, CliTypeIdentity? result = null, bool isStatic = false,
        params CliTypeIdentity[] parameters) =>
        new DelegateInvokeSupportChecker(_f, _f).Check(_f.Method(++_row, name, owner ?? Callback, result, isStatic, parameters: parameters));

    [Fact]
    public void AnInstanceInvokeOfAClosedDelegateTypeIsSupported() =>
        Assert.True(Check());

    [Fact]
    public void AMethodThatIsNotNamedInvokeIsNotSupported() =>
        Assert.False(Check(name: "BeginInvoke"));

    [Fact]
    public void AStaticInvokeIsNotSupported() =>
        Assert.False(Check(isStatic: true));

    [Fact]
    public void AnInvokeOfADelegateTypeWithGenericParametersIsNotSupported() =>
        Assert.False(Check(owner: MemberExecutionFixtures.OpenGeneric("Callback`1", valueType: false)));

    [Fact]
    public void AnInvokeOfATypeThatIsNoDelegateIsNotSupported() =>
        Assert.False(Check(owner: Type("Plain")));

    [Fact]
    public void AnInvokeThatReturnsNothingIsSupported() =>
        Assert.True(Check(result: MemberExecutionFixtures.Void));

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.NativeInt, true)]
    [InlineData(CliValueKind.V128, true)]
    [InlineData(CliValueKind.ManagedReference, true)]
    [InlineData(CliValueKind.ManagedAddress, false)]
    public void AResultOfAKindThatMayBeBoxedIsSupported(CliValueKind kind, bool supported) =>
        Assert.Equal(supported, Check(result: CliTypeIdentity.FromStackKind(kind)));

    [Fact]
    public void AStructResultIsSupported() =>
        Assert.True(Check(result: Pair));

    [Fact]
    public void AResultWithGenericParametersIsNotSupported() =>
        Assert.False(Check(result: MemberExecutionFixtures.OpenGeneric("Box`1")));

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.NativeInt, true)]
    [InlineData(CliValueKind.V128, true)]
    [InlineData(CliValueKind.ManagedReference, false)]
    public void ANullableResultIsSupportedWhenItsUnderlyingTypeIsANumber(CliValueKind underlying, bool supported)
    {
        _f.NullableTypes[Pair] = CliTypeIdentity.FromStackKind(underlying);

        Assert.Equal(supported, Check(result: Pair));
    }

    [Fact]
    public void ANullableResultWithGenericParametersIsNotSupported()
    {
        var open = MemberExecutionFixtures.OpenGeneric("Nullable`1");
        _f.NullableTypes[open] = Scalar;

        Assert.False(Check(result: open));
    }

    [Fact]
    public void AParameterOfAKindThatMayBeBoxedIsSupported() =>
        Assert.True(Check(parameters: [Scalar, Type("Text"), Pair]));

    [Fact]
    public void AParameterWithGenericParametersIsNotSupported() =>
        Assert.False(Check(parameters: [MemberExecutionFixtures.OpenGeneric("Box`1")]));

    [Fact]
    public void ANullableParameterIsNotSupported()
    {
        _f.NullableTypes[Pair] = Scalar;

        Assert.False(Check(parameters: [Pair]));
    }

    [Fact]
    public void AByRefParameterIsSupportedWhenItsElementIs() =>
        Assert.True(Check(parameters: [CliTypeIdentity.ManagedByReference(Scalar)]));

    [Fact]
    public void AByRefParameterOfAnUnsupportedElementIsNotSupported() =>
        Assert.False(Check(parameters: [CliTypeIdentity.ManagedByReference(MemberExecutionFixtures.OpenGeneric("Box`1"))]));

    [Fact]
    public void AByRefParameterWithNoElementIsNotSupported() =>
        Assert.False(Check(parameters: [CliTypeIdentity.Primitive("address", CliValueKind.ManagedAddress)]));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeSupportChecker(null!, _f));
        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeSupportChecker(_f, null!));
    }
}
