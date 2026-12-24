// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// Unsafe.As<TFrom, TTo>, AsRef and AsPointer on one address are views of it; no other call, owner or shape is.
public sealed class UnsafeViewClassifierTests
{
    private readonly UnsafeViewClassifier _classifier = new(new OperandCalledMethodResolver());

    [Theory]
    [InlineData("As", 2, true)]
    [InlineData("As", 1, false)]
    [InlineData("AsRef", 1, true)]
    [InlineData("AsPointer", 1, true)]
    [InlineData("Add", 1, false)]
    public void ViewsAreTheAddressOnlyUnsafeMethodsWithTheirArity(string name, int arity, bool view)
    {
        Assert.Equal(view, _classifier.IsView(Call(UnsafeType, name, arity)));
    }

    [Fact]
    public void AMethodOfAnotherTypeIsNoView() =>
        Assert.False(_classifier.IsView(Call(Big, "AsRef", 1)));

    [Fact]
    public void AnInstanceMethodIsNoView() =>
        Assert.False(_classifier.IsView(Call(UnsafeType, "AsRef", 1, isStatic: false)));

    [Fact]
    public void AMethodOfAnotherParameterShapeIsNoView() =>
        Assert.False(_classifier.IsView(Call(UnsafeType, "AsRef", 1, parameter: CliValueKind.I4)));

    [Fact]
    public void AnInstructionThatCallsNothingIsNoView() =>
        Assert.False(_classifier.IsView(new CilInstruction(0, 1, CilOperation.Pop, new CilOperand.None())));

    [Fact]
    public void RequiresTheCalledMethodResolver() =>
        Assert.Throws<ArgumentNullException>(() => new UnsafeViewClassifier(null!));

    private static CilInstruction Call(CliTypeIdentity owner, string name, int arity, bool isStatic = true,
        CliValueKind parameter = CliValueKind.ManagedAddress)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedAddress, parameter);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000020), name, isStatic, signature, 1)
        {
            GenericArity = arity,
        };
        return new CilInstruction(0, 1, CilOperation.Call, new CilOperand.MethodInstance(
            new MethodInstanceModel(definition, owner, [Big, Big], signature)));
    }
}
