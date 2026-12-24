// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class DirectConstrainedEditBuilderTests
{
    private static ConstrainedCallEdit Build(ResolvedConstrainedCall call) => new DirectConstrainedEditBuilder().Build(call);

    [Fact]
    public void ACallBindsToTheTargetWithTheOperationItIsDirectedAs()
    {
        var site = Site(operation: CilOperation.CallVirtual, concrete: Type(100, true));
        var call = Resolved(site);

        var edit = Build(call);

        Assert.Equal(CilOperation.Call, edit.Call.Operation);
        Assert.Equal(new CilOperand.MethodInstance(call.Target), edit.Call.Operand);
        Assert.Equal(site.Call.Offset, edit.Call.Offset);
        Assert.Null(edit.Boxed);
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.LoadFunction)]
    public void ACallOrAnAddressThatBindsDropsThePrefix(CilOperation operation) =>
        Assert.True(Build(Resolved(Site(operation: operation, concrete: Type(100, false)))).DropsPrefix);

    [Fact]
    public void AVirtualCallOnAValueTypesOwnInstanceMethodDropsThePrefixForTheManagedPointerTheMethodTakes()
    {
        var concrete = Type(100, true);

        var edit = Build(Resolved(Site(operation: CilOperation.CallVirtual, concrete: concrete, implementation: Method(11, 100))));

        Assert.True(edit.DropsPrefix);
    }

    [Fact]
    public void AVirtualCallOnAValueTypeKeepsThePrefixForAMethodItInherits()
    {
        var edit = Build(Resolved(Site(
            operation: CilOperation.CallVirtual, concrete: Type(100, true), implementation: Method(11, 999))));

        Assert.False(edit.DropsPrefix);
    }

    [Fact]
    public void AVirtualCallOnAValueTypeKeepsThePrefixForAStaticMethod()
    {
        var edit = Build(Resolved(Site(
            operation: CilOperation.CallVirtual, concrete: Type(100, true), implementation: Method(11, 100, isStatic: true))));

        Assert.False(edit.DropsPrefix);
    }

    [Fact]
    public void AVirtualCallOnAReferenceTypeKeepsThePrefixAndTheVirtualCall()
    {
        var concrete = Type(100, false, isSealed: true);

        var edit = Build(Resolved(Site(operation: CilOperation.CallVirtual, concrete: concrete, implementation: Method(11, 100))));

        Assert.False(edit.DropsPrefix);
        Assert.Equal(CilOperation.CallVirtual, edit.Call.Operation);
    }
}

public sealed class BoxingConstrainedEditBuilderTests
{
    [Fact]
    public void ADefaultInterfaceMethodIsCalledVirtuallyOnABoxOfTheValueKeepingTheOperandOfTheCall()
    {
        var site = Site(index: 5, operation: CilOperation.Call);
        var call = Resolved(site);

        var edit = new DefaultInterfaceBoxEditBuilder().Build(call);

        Assert.False(edit.DropsPrefix);
        Assert.Equal(CilOperation.CallVirtual, edit.Call.Operation);
        Assert.Equal(site.Call.Operand, edit.Call.Operand);
        Assert.Equal(new BoxedConstrainedCall(4, site.ConstrainedType, call.Target.Signature.ParameterSignatureTypes), edit.Boxed);
    }

    [Fact]
    public void AMethodAReferenceTypeImplementsIsCalledDirectlyOnABoxOfTheValue()
    {
        var site = Site(index: 9, operation: CilOperation.CallVirtual);
        var call = Resolved(site, target: Method(11, 12, parameter: LongType));

        var edit = new ReferenceImplementationBoxEditBuilder().Build(call);

        Assert.False(edit.DropsPrefix);
        Assert.Equal(CilOperation.Call, edit.Call.Operation);
        Assert.Equal(new CilOperand.MethodInstance(call.Target), edit.Call.Operand);
        Assert.Equal(8, edit.Boxed!.Prefix);
        Assert.Equal(site.ConstrainedType, edit.Boxed.Type);
        Assert.Equal([LongType], edit.Boxed.Arguments.ToArray());
    }
}
