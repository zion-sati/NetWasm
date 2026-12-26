// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

public sealed class ByRefMemoryChangeDeciderTests
{
    [Theory]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.CopyObject)]
    [InlineData(CilOperation.InitializeObject)]
    [InlineData(CilOperation.CopyBlock)]
    [InlineData(CilOperation.InitializeBlock)]
    [InlineData(CilOperation.CompareExchange)]
    [InlineData(CilOperation.StoreArrayElementReference)]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    public void AStoreToMemoryChangesIt(CilOperation operation) =>
        Assert.True(Decider(".cctor").Decide(I(0, operation)));

    [Theory]
    [InlineData(CilOperation.LoadStaticField)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    public void AStaticAccessChangesMemoryWhenItsTypeHasAStaticConstructor(CilOperation operation)
    {
        Assert.True(Decider(".cctor").Decide(I(0, operation)));
        Assert.False(Decider("Create").Decide(I(0, operation)));
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.Add)]
    public void AReadOrASlotStoreDoesNot(CilOperation operation) =>
        Assert.False(Decider(".cctor").Decide(I(0, operation)));

    [Fact]
    public void RejectsMissingCollaboratorsAndInstructions()
    {
        var program = new Program("Create");
        Assert.Throws<ArgumentNullException>(() => new ByRefMemoryChangeDecider(null!, program, program));
        Assert.Throws<ArgumentNullException>(() => new ByRefMemoryChangeDecider(program, null!, program));
        Assert.Throws<ArgumentNullException>(() => new ByRefMemoryChangeDecider(program, program, null!));
        Assert.Throws<ArgumentNullException>(() => Decider("Create").Decide(null!));
    }

    private static ByRefMemoryChangeDecider Decider(string method)
    {
        var program = new Program(method);
        return new(program, program, program);
    }

    // Every static is of one type, whose only method has the name given.
    private sealed class Program(string method) : IStaticFieldOwnerReader, ITypeRepository, IMethodRepository
    {
        private static readonly EntityKey MethodKey = new(TypeKey.Assembly, 0x06000001);

        public StaticFieldOwner Read(CilInstruction access) => new(TypeKey, null);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Tests", "Holder", false, [], [MethodKey]);

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, TypeKey, method, true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    }
}
