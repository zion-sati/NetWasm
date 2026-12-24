// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class FieldArgumentLayoutReaderTests
{
    private static FieldArgumentLayout Read(MethodSignatureModel signature, bool isStatic = true) =>
        new FieldArgumentLayoutReader(new PairShapes()).Read(Definition("Method", signature, isStatic), signature);

    [Fact]
    public void AStructPassedByItsFieldsTakesAParameterPerFieldAndNoneForItself()
    {
        var layout = Read(new MethodSignatureModel(IntType, [Pair, IntType]));

        Assert.Equal([-1, 2], layout.ArgumentParameters);
        Assert.Equal(PairShape, layout.Arguments[0].Shape);
        Assert.Equal(0, layout.Arguments[0].FirstParameter);
        Assert.Single(layout.Arguments);
    }

    [Fact]
    public void AnInstanceMethodsReceiverTakesTheFirstParameterAndIsNeverPassedByItsFields()
    {
        var layout = Read(new MethodSignatureModel(IntType, [Pair]), isStatic: false);

        Assert.Equal([0, -1], layout.ArgumentParameters);
        Assert.Equal(1, layout.Arguments[1].FirstParameter);
    }

    [Fact]
    public void AStructTheConventionDoesNotPassByItsFieldsTakesOneParameter()
    {
        var layout = Read(new MethodSignatureModel(IntType, [Other]));

        Assert.Equal([0], layout.ArgumentParameters);
        Assert.Empty(layout.Arguments);
    }

    [Fact]
    public void AStructWithGenericParametersTakesOneParameter()
    {
        var open = CliTypeIdentity.GenericInstantiation(Pair, [CliTypeIdentity.GenericParameter(false, 0)]);

        var layout = Read(new MethodSignatureModel(IntType, [open]));

        Assert.Equal([0], layout.ArgumentParameters);
        Assert.Empty(layout.Arguments);
    }

    [Fact]
    public void AReturnedStructTheConventionDoesNotReturnInResultsTakesTheFirstParameterAsItsBuffer()
    {
        var layout = Read(new MethodSignatureModel(Other, [Pair]));

        Assert.Equal([-1], layout.ArgumentParameters);
        Assert.Equal(1, layout.Arguments[0].FirstParameter);
    }

    [Fact]
    public void AReturnedStructPassedInResultsTakesNoBuffer()
    {
        var layout = Read(new MethodSignatureModel(Pair, [Pair]));

        Assert.Equal(0, layout.Arguments[0].FirstParameter);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reader = new FieldArgumentLayoutReader(new PairShapes());
        var signature = new MethodSignatureModel(IntType, []);

        Assert.Throws<ArgumentNullException>(() => new FieldArgumentLayoutReader(null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, signature));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Definition("Method", signature), null!));
    }
}
