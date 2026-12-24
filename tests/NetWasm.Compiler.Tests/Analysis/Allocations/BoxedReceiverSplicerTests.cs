// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static BoxedReceiverFixtures;

public sealed class BoxedReceiverSplicerTests
{
    private readonly IBoxedReceiverSplicer _splicer = Assert.IsAssignableFrom<IBoxedReceiverSplicer>(new BoxedReceiverSplicer());

    [Fact]
    public void ASiteBecomesACopyWithAConstrainedCall()
    {
        var result = _splicer.Splice(ReceiverBody(), [new(1, 2, 6, Value)]);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadLocalAddress, CilOperation.Nop,
                CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.Add, CilOperation.Constrained,
                CilOperation.CallVirtual, CilOperation.BranchIfTrue, CilOperation.Return, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        // The copy lives in a new local of the value's type.
        Assert.Equal([CliValueKind.I4, Value.StackKind], result.Locals.ToArray());
        Assert.Equal(Value, result.LocalSignatureTypes[^1]);
        Assert.Equal(new CilOperand.Index(1), result.Instructions[1].Operand);
        Assert.Equal(new CilOperand.Index(1), result.Instructions[2].Operand);
        Assert.Equal(new CilOperand.TypeIdentity(Value), result.Instructions[7].Operand);
        Assert.Equal(Area, result.Instructions[8].Operand);
        // Branches follow their targets; every instruction keeps its source offset.
        Assert.Equal(new CilOperand.BranchTarget(11), result.Instructions[9].Operand);
        Assert.Equal([0, 1, 1, 2, 3, 4, 5, 6, 6, 7, 8, 9], result.Instructions.Select(static instruction => instruction.SourceOffset));
        Assert.Equal([.. Enumerable.Range(0, 12)], result.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void ASiteWithoutACastKeepsTheInstructionsBetween()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(3, CilOperation.CallVirtual, Area),
            I(4, CilOperation.Return));

        var result = _splicer.Splice(body, [new(1, null, 3, Value)]);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadLocalAddress, CilOperation.LoadInt32,
                CilOperation.Constrained, CilOperation.CallVirtual, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void EachSiteGetsItsOwnLocal()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.CallVirtual, Area),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(6, CilOperation.CallVirtual, Area),
            I(7, CilOperation.Return));

        var result = _splicer.Splice(body, [new(1, null, 2, Value), new(5, null, 6, Value)]);

        Assert.Equal([CliValueKind.I4, Value.StackKind, Value.StackKind], result.Locals.ToArray());
        Assert.Equal(
            [new CilOperand.Index(1), new CilOperand.Index(1), new CilOperand.Index(2), new CilOperand.Index(2)],
            result.Instructions.Where(static instruction => instruction.Operation is CilOperation.StoreLocal or CilOperation.LoadLocalAddress)
                .Select(static instruction => instruction.Operand));
    }

    // The call keeps its site, as the instructions copied as they are keep theirs; the copy that replaces the box and
    // the constrained prefix name no call.
    [Fact]
    public void TheCallKeepsItsCallSite()
    {
        var body = CallSiteStamps.Stamp(ReceiverBody());

        var result = _splicer.Splice(body, [new(1, 2, 6, Value)]);

        Assert.Equal(CilOperation.CallVirtual, Assert.Single(result.Instructions, instruction => instruction.CallSite == body.Instructions[6].CallSite)
            .Operation);
        Assert.Equal(0, Assert.Single(result.Instructions, static instruction => instruction.Operation == CilOperation.Constrained).CallSite);
        Assert.Equal([1, 0, 0, 1, 1, 1, 1, 1, 1, 1], Enumerable.Range(0, 10).Select(index => CallSiteStamps.Copies(body, result, index)));
    }

    // A lowered runtime-async method's suspension return leaves its protected blocks (CilInstruction.Suspends); like
    // every instruction the splice keeps, it keeps all it carries, its line among them.
    [Fact]
    public void KeptInstructionsKeepWhatTheyCarry()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.CastClass, new CilOperand.TypeIdentity(Shape)),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(4, CilOperation.CallVirtual, Area),
            I(5, CilOperation.Return) with { Suspends = true, SequencePointOffset = 9 });

        var result = _splicer.Splice(body, [new(1, 2, 4, Value)]);

        var suspension = Assert.Single(result.Instructions, static instruction => instruction.Suspends);
        Assert.Same(result.Instructions[^1], suspension);
        Assert.Equal(CilOperation.Return, suspension.Operation);
        Assert.Equal(5, suspension.SourceOffset);
        Assert.Equal(9, suspension.SequencePointOffset);
        Assert.Equal(9, suspension.LineOffset);
    }

    [Fact]
    public void RejectsAMissingBodyAndMissingSites()
    {
        Assert.Throws<ArgumentNullException>(() => _splicer.Splice(null!, []));
        Assert.Throws<ArgumentNullException>(() => _splicer.Splice(ReceiverBody(), null!));
    }
}
