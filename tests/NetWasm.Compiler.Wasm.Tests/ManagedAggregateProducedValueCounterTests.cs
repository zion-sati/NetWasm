// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ManagedAggregateProducedValueCounterTests
{
    private static readonly AssemblyIdentity Assembly = new("produced-counter-tests");
    private static readonly CliTypeIdentity Container = CliTypeIdentity.Named(Assembly, "Tests", "Container", false);

    private readonly IManagedAggregateProducedValueCounter _counter =
        Assert.IsAssignableFrom<IManagedAggregateProducedValueCounter>(
            new ManagedAggregateProducedValueCounter(new Methods()));

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.I4, 1)]
    [InlineData(CliValueKind.ManagedReference, 1)]
    public void AMethodInstanceCallProducesItsResultUnlessItReturnsNothing(CliValueKind returns, int produced)
    {
        var definition = Definition(1, MethodSignatureModel.Create(returns));
        var operand = new CilOperand.MethodInstance(new(definition, Container, [], definition.Signature));

        Assert.Equal(produced, _counter.Count(Instruction(CilOperation.Call, operand)));
        Assert.Equal(produced, _counter.Count(Instruction(CilOperation.CallVirtual, operand)));
    }

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.F8, 1)]
    public void ACallToAnEntityIsLookedUpInTheRepository(CliValueKind returns, int produced)
    {
        var definition = Definition(2, MethodSignatureModel.Create(returns));
        var counter = new ManagedAggregateProducedValueCounter(new Methods(definition));

        Assert.Equal(produced, counter.Count(Instruction(CilOperation.Call, new CilOperand.Entity(definition.Key))));
    }

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.I8, 1)]
    public void AnIndirectCallProducesTheResultOfItsCallSite(CliValueKind returns, int produced)
    {
        var operand = new CilOperand.CallSite(MethodSignatureModel.Create(returns));

        Assert.Equal(produced, _counter.Count(Instruction(CilOperation.CallIndirect, operand)));
    }

    [Fact]
    public void StoresBranchesReturnsAndPrefixesProduceNothing()
    {
        CilOperation[] producesNothing =
        [
            CilOperation.Nop, CilOperation.Pop, CilOperation.Branch, CilOperation.BranchIfTrue,
            CilOperation.BranchIfFalse, CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
            CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
            CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
            CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
            CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
            CilOperation.StoreArgument, CilOperation.StoreLocal, CilOperation.StoreField,
            CilOperation.StoreStaticField, CilOperation.StoreObject, CilOperation.CopyObject,
            CilOperation.InitializeObject, CilOperation.CopyBlock, CilOperation.InitializeBlock,
            CilOperation.InitializeArrayData, CilOperation.StoreArrayElementReference,
            CilOperation.StoreArrayElement, CilOperation.StoreRectangularArrayElement,
            CilOperation.Constrained, CilOperation.Volatile, CilOperation.Readonly, CilOperation.Unaligned,
            CilOperation.Break, CilOperation.Throw, CilOperation.Rethrow, CilOperation.Leave,
            CilOperation.EndFinally, CilOperation.EndFilter, CilOperation.Return,
        ];

        foreach (var operation in producesNothing)
        {
            Assert.True(0 == _counter.Count(Instruction(operation, new CilOperand.None())), operation.ToString());
        }
    }

    [Fact]
    public void EveryOtherInstructionProducesOneValue()
    {
        CilOperation[] producesOne =
        [
            CilOperation.LoadArgument, CilOperation.LoadLocal, CilOperation.LoadNull, CilOperation.Duplicate,
            CilOperation.LoadField, CilOperation.Add, CilOperation.NewObject,
        ];

        foreach (var operation in producesOne)
        {
            Assert.True(1 == _counter.Count(Instruction(operation, new CilOperand.None())), operation.ToString());
        }
    }

    [Fact]
    public void ARepositoryIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateProducedValueCounter(null!));
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) =>
        new(0, 1, operation, operand);

    private static MethodDefinitionModel Definition(int token, MethodSignatureModel signature) =>
        new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), "Method", true, signature, 1);

    private sealed class Methods(params MethodDefinitionModel[] methods) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
    }
}
