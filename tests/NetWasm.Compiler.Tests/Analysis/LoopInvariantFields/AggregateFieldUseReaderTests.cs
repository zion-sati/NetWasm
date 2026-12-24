// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

namespace NetWasm.Compiler.Tests.Analysis.LoopInvariantFields;

public sealed class AggregateFieldUseReaderTests
{
    private const CilOperation Address = CilOperation.LoadLocalAddress;
    private readonly Projections _projections = new();

    [Fact]
    public void AnAddressTheNextInstructionReadsAFieldThroughIsAFieldUse()
    {
        var body = IdempotentLoopFixture.Body(code => code.Local(Address, 1).Op(CilOperation.LoadField).Op(CilOperation.Pop)
            .Local(Address, 2).Op(CilOperation.LoadField).Op(CilOperation.Pop).Return());

        var read = Read(body);

        Assert.Equal([0, 3], read.Uses.Keys.Order());
        Assert.Equal(1, read.Uses[0].Local);
        Assert.Same(body.Instructions[1], read.Uses[0].Projection.Instruction);
        Assert.Equal(2, read.Uses[3].Local);
        Assert.Empty(read.OtherwiseAddressed);
        Assert.Equal([body.LocalSignatureTypes[1], body.LocalSignatureTypes[2]], _projections.Types);
    }

    [Fact]
    public void AnAddressUsedOtherwiseNamesItsLocal()
    {
        var read = Read(IdempotentLoopFixture.Body(code => code.Local(Address, 1).Op(CilOperation.Pop)
            .Local(Address, 9).Op(CilOperation.LoadField).Op(CilOperation.Pop).Return()));

        Assert.Empty(read.Uses);
        Assert.Equal([1, 9], read.OtherwiseAddressed.Order());
    }

    // The address ends its block, or the instruction after it is not the one it falls to.
    [Fact]
    public void OnlyTheInstructionAnAddressFallsToInItsBlockReadsIt()
    {
        var ended = IdempotentLoopFixture.Body(code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "read")
            .Local(Address, 1).Label("read").Op(CilOperation.LoadField).Return());
        var apart = IdempotentLoopFixture.Body(code => code.Local(Address, 1).Op(CilOperation.LoadField).Return());

        Assert.Equal([1], Read(ended).OtherwiseAddressed);
        Assert.Equal([1], Read(apart with
        {
            Instructions = apart.Instructions.SetItem(0, apart.Instructions[0] with { NextOffset = 7 }),
        }).OtherwiseAddressed);
    }

    [Fact]
    public void AGraphIsRequired() =>
        Assert.Throws<ArgumentNullException>("graph", () => new AggregateFieldUseReader(_projections).Read(null!));

    private AggregateFieldUses Read(CilMethodBody body) =>
        new AggregateFieldUseReader(_projections).Read(new ControlFlowGraphBuilderFactory().Create().Build(body));

    // Every field load is a projection.
    private sealed class Projections : IFieldProjectionResolver
    {
        public List<CliTypeIdentity> Types { get; } = [];

        public FieldProjection? Resolve(CliTypeIdentity aggregateType, CilInstruction instruction)
        {
            if (instruction.Operation != CilOperation.LoadField) return null;
            Types.Add(aggregateType);
            return new(instruction, null!);
        }
    }
}
