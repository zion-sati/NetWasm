// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The emitter's stack walks take an instruction's pops and pushes from the stack effect table, and a call's, callvirt's
// or newobj's from the method it names, by instance or by token.
public sealed class InstructionStackEffectResolverTests
{
    private static readonly EntityKey Named = Key(0x06000020);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Owner", isValueType: false);

    [Fact]
    public void RejectsAMissingMethodRepository() =>
        Assert.Throws<ArgumentNullException>(() => new InstructionStackEffectResolver(null!));

    [Fact]
    public void RejectsAMissingInstruction() =>
        Assert.Throws<ArgumentNullException>(() => new InstructionStackEffectResolver(new Methods(null)).Resolve(null!));

    // dup is in the table, so no method is asked.
    [Fact]
    public void TheTableAnswersFirst() =>
        Assert.Equal((1, 2), new InstructionStackEffectResolver(new Methods(null)).Resolve(I(0, CilOperation.Duplicate)));

    // calli's effect lies in its signature, which the walk does not read.
    [Fact]
    public void AnInstructionOutsideTheTableThatNamesNoMethodHasNoKnownEffect() =>
        Assert.Null(new InstructionStackEffectResolver(new Methods(null)).Resolve(I(0, CilOperation.CallIndirect)));

    // Each names a method of two parameters: a static void call pops them, an instance call its receiver too and pushes
    // what it returns, and newobj pops the arguments and pushes the object it makes.
    [Theory]
    [InlineData(CilOperation.Call, true, false, 2, 0)]
    [InlineData(CilOperation.Call, false, true, 3, 1)]
    [InlineData(CilOperation.CallVirtual, false, false, 3, 0)]
    [InlineData(CilOperation.NewObject, false, false, 2, 1)]
    public void ACallByInstanceCountsItsSignature(CilOperation operation, bool isStatic, bool returns, int pops, int pushes)
    {
        var definition = Definition(isStatic, returns);
        var called = new CilOperand.MethodInstance(new MethodInstanceModel(definition, Owner, [], definition.Signature));

        Assert.Equal((pops, pushes), new InstructionStackEffectResolver(new Methods(null)).Resolve(I(0, operation, called)));
    }

    // A definition's signature counts the same as any of its instances'.
    [Theory]
    [InlineData(CilOperation.Call, true, false, 2, 0)]
    [InlineData(CilOperation.Call, false, true, 3, 1)]
    [InlineData(CilOperation.CallVirtual, false, false, 3, 0)]
    [InlineData(CilOperation.NewObject, false, false, 2, 1)]
    public void ACallByTokenCountsItsDefinitionsSignature(CilOperation operation, bool isStatic, bool returns, int pops, int pushes) =>
        Assert.Equal((pops, pushes), new InstructionStackEffectResolver(new Methods(Definition(isStatic, returns)))
            .Resolve(I(0, operation, new CilOperand.Entity(Named))));

    // A call names its method by instance or by token; any other operand is a decoder fault and fails here, with the
    // frame planner's diagnostic.
    [Theory]
    [InlineData(CilOperation.Call, "call has no method operand")]
    [InlineData(CilOperation.CallVirtual, "call has no method operand")]
    [InlineData(CilOperation.NewObject, "constructor has no method operand")]
    public void ACallNamingItsMethodOtherwiseFails(CilOperation operation, string message) =>
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() =>
            new InstructionStackEffectResolver(new Methods(null)).Resolve(I(0, operation, new CilOperand.Index(0)))).Message);

    private static MethodDefinitionModel Definition(bool isStatic, bool returns) => new(Named, TypeKey, "F", isStatic,
        new MethodSignatureModel(returns ? CliValueKind.I8 : CliValueKind.Void, [CliValueKind.I4, CliValueKind.I4]), 1);

    // The one method a call by token names; asking for any other fails the test.
    private sealed class Methods(MethodDefinitionModel? method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            key == Named && method is not null ? method : throw new InvalidOperationException("No method was expected.");
    }
}
