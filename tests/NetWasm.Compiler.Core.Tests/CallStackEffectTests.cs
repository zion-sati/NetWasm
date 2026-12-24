// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// A call's arguments and stack effect (ECMA-335 II.15.4.1, III.3.19, III.3.20, III.4.21): the receiver counts unless the
// method is static or newobj makes it; a call pushes its result unless it returns void, a newobj its object; a calli
// also takes the function pointer. The method models answer from their own facts, an instance from its definition's
// static-ness and its own (instantiated) signature.
public sealed class CallStackEffectTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void AReceiverCountsAsTheFirstArgument(bool hasReceiver, int expected) =>
        Assert.Equal(expected, MethodSignatureModel.Create(Void, Int32, Int32).ArgumentCount(hasReceiver));

    [Theory]
    [InlineData(CilOperation.Call, false, true, 3, 1)]
    [InlineData(CilOperation.CallVirtual, false, true, 3, 1)]
    [InlineData(CilOperation.Call, true, true, 2, 1)]
    [InlineData(CilOperation.Call, false, false, 3, 0)]
    [InlineData(CilOperation.CallVirtual, true, false, 2, 0)]
    [InlineData(CilOperation.NewObject, false, false, 2, 1)]
    public void ACallTakesItsArgumentsAndPushesItsResult(
        CilOperation operation, bool isStatic, bool returnsValue, int pops, int pushes)
    {
        var signature = MethodSignatureModel.Create(returnsValue ? Int32 : Void, Int32, Int32);

        Assert.Equal((pops, pushes), signature.CallStackEffect(operation, isStatic));
    }

    [Fact]
    public void AnInstructionThatCallsNoMethodHasNoCallStackEffect()
    {
        var signature = MethodSignatureModel.Create(Int32);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => signature.CallStackEffect(CilOperation.CallIndirect, true));
        Assert.Equal("operation", thrown.ParamName);
    }

    [Theory]
    [InlineData(true, 3, 1)]
    [InlineData(false, 3, 0)]
    public void ACalliAlsoTakesTheFunctionPointer(bool returnsValue, int pops, int pushes) =>
        Assert.Equal((pops, pushes), MethodSignatureModel.Create(returnsValue ? Int32 : Void, Int32, Int32).IndirectCallStackEffect());

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void AMethodDefinitionCountsItsReceiverUnlessStatic(bool isStatic, int expected)
    {
        var method = Definition(isStatic, MethodSignatureModel.Create(Int32, Int32));

        Assert.Equal(expected, method.ArgumentCount);
        Assert.Equal((expected, 1), method.CallStackEffect(CilOperation.Call));
        Assert.Equal((1, 1), method.CallStackEffect(CilOperation.NewObject));
    }

    // Argument 0 is the receiver of an instance method, so its first parameter is argument 1; a static method's is 0.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void TheFirstParameterFollowsTheReceiver(bool isStatic, int expected)
    {
        var definition = Definition(isStatic, MethodSignatureModel.Create(Void, Int32));
        var instance = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false), [],
            definition.Signature);

        Assert.Equal(expected, definition.FirstParameterArgument);
        Assert.Equal(expected, instance.FirstParameterArgument);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    public void AMethodInstanceCountsItsOwnSignatureAndItsDefinitionsReceiver(bool isStatic, int expected)
    {
        // The instance's signature has two parameters where its definition's has one, so a count from the definition's
        // signature would differ.
        var definition = Definition(isStatic, MethodSignatureModel.Create(Void, Int32));
        var instance = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false), [],
            MethodSignatureModel.Create(Void, Int32, Int32));

        Assert.Equal(expected, instance.ArgumentCount);
        Assert.Equal((expected, 0), instance.CallStackEffect(CilOperation.CallVirtual));
        Assert.Equal((2, 1), instance.CallStackEffect(CilOperation.NewObject));
    }

    private static MethodDefinitionModel Definition(bool isStatic, MethodSignatureModel signature) =>
        new(new(Assembly, 0x06000001), Owner, "Run", isStatic, signature, 1);
}
