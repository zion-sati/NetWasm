// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ValueTypeFieldBodies;

// A load of a local or an argument of a value type is stood in for by the load of its address; any other load has none.
public sealed class ValueTypeAddressLoadSelectorTests
{
    private readonly ValueTypeAddressLoadSelector _selector = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AValueTypeLocalIsLoadedByItsAddress(bool generic)
    {
        var body = Body(Method(isStatic: true), [generic ? GenericValue : Value], Load(0, CilOperation.LoadLocal, 0), FieldLoad(1));

        Assert.Equal(CilOperation.LoadLocalAddress, _selector.Select(body, body.Instructions[0]));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void AValueTypeArgumentIsLoadedByItsAddressByItsParameterIndex(bool isStatic, int argumentIndex)
    {
        var body = Body(Method(isStatic, Value), [], Load(0, CilOperation.LoadArgument, argumentIndex), FieldLoad(1));

        Assert.Equal(CilOperation.LoadArgumentAddress, _selector.Select(body, body.Instructions[0]));
    }

    [Fact]
    public void AGenericValueParameterIsReadFromTheConstructedMethodSignature()
    {
        var definition = Method(isStatic: true, CliTypeIdentity.GenericParameter(method: true, 0));
        var body = Body(definition, [], Load(0, CilOperation.LoadArgument, 0), FieldLoad(1)) with
        {
            MethodInstance = new MethodInstanceModel(
                definition,
                CliTypeIdentity.Named(Assembly, "Fixtures", "Host", isValueType: false),
                [Value],
                MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.I4), Value)),
        };

        Assert.Equal(CilOperation.LoadArgumentAddress, _selector.Select(body, body.Instructions[0]));
    }

    // A value-type instance receiver is already a managed address.
    [Fact]
    public void AValueTypeThisReceiverIsLeftAlone()
    {
        var method = Method(isStatic: false);
        var body = Body(method, [], Load(0, CilOperation.LoadArgument, 0), FieldLoad(1)) with
        {
            MethodInstance = new MethodInstanceModel(method, Value, [], method.Signature),
        };

        Assert.Null(_selector.Select(body, body.Instructions[0]));
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal, true)]
    [InlineData(CilOperation.LoadArgument, false)]
    public void AScalarLocalOrArgumentIsLeftAlone(CilOperation operation, bool local)
    {
        var scalar = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var body = Body(Method(isStatic: true, scalar), local ? [scalar] : [], Load(0, operation, 0), FieldLoad(1));

        Assert.Null(_selector.Select(body, body.Instructions[0]));
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal, 1)]
    [InlineData(CilOperation.LoadArgument, 1)]
    [InlineData(CilOperation.StoreLocal, 0)]
    public void AnIndexBeyondTheLocalsOrTheParametersOrAnotherOperationIsLeftAlone(CilOperation operation, int index)
    {
        var body = Body(Method(isStatic: true, Value), [Value], new CilInstruction(0, 1, operation, new CilOperand.Index(index)), FieldLoad(1));

        Assert.Null(_selector.Select(body, body.Instructions[0]));
    }

    [Fact]
    public void AnInstructionWithNoIndexIsLeftAlone()
    {
        var body = Body(Method(isStatic: true, Value), [Value], new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()), FieldLoad(1));

        Assert.Null(_selector.Select(body, body.Instructions[0]));
    }
}
