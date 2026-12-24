// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedCallClassifierTests
{
    private static readonly CliTypeIdentity InterfaceType = Named("Interface");
    private static readonly CliTypeIdentity ReferenceType = Named("Reference");
    private static readonly CliTypeIdentity ValueType = Named("Value", true);

    private static ConstrainedCallClassifier Create(bool takesReceiver = false) =>
        new(
            new MapDefinitions(
                (InterfaceType, Type(200, false, isInterface: true)),
                (ReferenceType, Type(201, false)),
                (ValueType, Type(202, true))),
            new FixedReceivers(takesReceiver));

    private static ResolvedConstrainedCall CallOf(
        CilOperation operation = CilOperation.Call, bool isValueType = true, bool isStatic = false,
        int declaringToken = 300, CliTypeIdentity? target = null)
    {
        var concrete = Type(100, isValueType);
        return Resolved(
            Site(concrete: concrete, implementation: Method(11, declaringToken, isStatic: isStatic), operation: operation),
            targetDeclaringType: target ?? ReferenceType);
    }

    [Fact]
    public void AValueTypeThatDoesNotImplementADefaultInterfaceMethodCallsItOnABox() =>
        Assert.Equal(ConstrainedCallKind.DefaultInterfaceBox, Create().Classify(CallOf(target: InterfaceType)));

    [Fact]
    public void AValueTypeWhoseMethodAReferenceTypeImplementsCallsItOnABox() =>
        Assert.Equal(ConstrainedCallKind.ReferenceImplementationBox, Create().Classify(CallOf(target: ReferenceType)));

    [Fact]
    public void AMethodWhoseEmitterReadsTheValueAtTheManagedPointerKeepsTheReference() =>
        Assert.Equal(ConstrainedCallKind.Direct, Create(takesReceiver: true).Classify(CallOf(target: ReferenceType)));

    [Fact]
    public void AMethodTheValueTypeImplementsItselfBindsDirectly() =>
        Assert.Equal(ConstrainedCallKind.Direct, Create().Classify(CallOf(declaringToken: 100, target: ValueType)));

    [Fact]
    public void AMethodAValueTypeInheritsFromAnotherValueTypeBindsDirectly() =>
        Assert.Equal(ConstrainedCallKind.Direct, Create().Classify(CallOf(target: ValueType)));

    [Theory]
    [InlineData(CilOperation.Call, false, false)]
    [InlineData(CilOperation.Call, true, true)]
    [InlineData(CilOperation.LoadFunction, false, true)]
    public void AReferenceTypesCallAStaticMethodAndAnAddressBindDirectly(CilOperation operation, bool isStatic, bool isValueType)
    {
        var call = CallOf(operation, isValueType, isStatic, target: InterfaceType);

        Assert.Equal(ConstrainedCallKind.Direct, Create().Classify(call));
    }

    [Fact]
    public void AVirtualCallOnAReferenceTypeBindsDirectly() =>
        Assert.Equal(ConstrainedCallKind.Direct, Create().Classify(CallOf(CilOperation.CallVirtual, isValueType: false, target: InterfaceType)));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallClassifier(null!, new FixedReceivers(false)));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallClassifier(new MapDefinitions(), null!));
    }

    private sealed class FixedReceivers(bool takes) : IConstrainedReceiverIntrinsicChecker
    {
        public bool Check(MethodDefinitionModel implementation) => takes;
    }
}
