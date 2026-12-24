// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// The walk's contract with its step: every instruction is offered to the step first, with the method a call resolves
// to; what the step reads, the walk does not read again. Then the walk's own reading, with a scripted step that reads
// ldarg.0 as the object, a call of Set as a store of First, and the locals: its joins, handlers, spills and the
// instructions it reads itself. The real steps are pinned with it by ConstructorFieldStoresTests.
public sealed class ConstructorFieldWalkTests
{
    private static readonly MethodInstanceModel Constructor = Method(1, returns: Void, isStatic: false, name: ".ctor");
    // ldarg.1 an int to branch on, ldarg.2 an object.
    private static readonly MethodInstanceModel Branching = Method(2, returns: Void, parameters: [Int32, Object], isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel Set = Method(7, returns: Void);
    private static readonly EntityKey Exception = new(Assembly, 0x02000002);
    private static readonly MethodInstanceModel Effect = Method(5, returns: Void);
    private static readonly MethodInstanceModel Unknown = Method(6, returns: Void, name: "Unresolved");
    private static readonly EntityKey First = new(Assembly, 0x04000010);
    private static readonly EntityKey Second = new(Assembly, 0x04000011);

    [Fact]
    public void EveryInstructionIsOfferedToTheStepWithTheMethodACallResolvesTo()
    {
        var step = new Recording(reads: static _ => false);
        Walk().Walk(Body(Constructor, [Call(Effect), Call(Unknown), New(Owner), Pop(), Ret()]), [], step);
        // Once as the blocks settle, once more as the failures are read.
        (CilOperation, string?)[] once =
            [(CilOperation.Call, "M5"), (CilOperation.Call, null), (CilOperation.NewObject, ".ctor"), (CilOperation.Pop, null), (CilOperation.Return, null)];
        Assert.Equal([.. once, .. once], step.Offered.Select(static offer => (offer.Operation, offer.Callee?.Definition.Name)));
    }

    // A ret the step reads fails nothing; one it leaves to the walk fails every field not set.
    [Fact]
    public void WhatTheStepReadsTheWalkDoesNotReadAgain()
    {
        var body = Body(Constructor, [Ret()]);
        Assert.True(Walk().Walk(body, [First, Second, First], new Recording(reads: static operation => operation == CilOperation.Return))
            .Stored.SetEquals([First, Second]));
        var result = Walk().Walk(body, [First, Second], new Recording(reads: static _ => false));
        Assert.Empty(result.Stored);
        Assert.False(result.Escaped);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var body = Body(Constructor, [Ret()]);
        var step = new Recording(reads: static _ => false);
        Assert.Throws<ArgumentNullException>(() => Walk().Walk(null!, [], step));
        Assert.Throws<ArgumentNullException>(() => Walk().Walk(body, null!, step));
        Assert.Throws<ArgumentNullException>(() => Walk().Walk(body, [], null!));
    }

    [Fact]
    public void AFieldSetBeforeTheReturnIsStored()
    {
        var result = Walk().Walk(Body(Constructor, [Call(Set), Ret()]), [First], new Script());
        Assert.Equal([First], result.Stored);
        Assert.False(result.Escaped);
    }

    // if (b) {} else Set(); and if (b) Set(); else {}: a field set on one edge into the join is not set there, whichever
    // edge the walk follows first.
    [Fact]
    public void AJoinKeepsOnlyTheFieldsEveryEdgeSet()
    {
        Assert.Empty(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Call(Set), Branch(CilOperation.Branch, 5), Nop(), Ret()]).Stored);
        Assert.Empty(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Nop(), Branch(CilOperation.Branch, 5), Call(Set), Ret()]).Stored);
        Assert.Equal([First], Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Call(Set), Branch(CilOperation.Branch, 5), Call(Set), Ret()])
            .Stored);
    }

    // The object on one edge and null on the other: the value at the join may be the object, so popping it shows it.
    [Fact]
    public void AStackValueHoldingTheObjectOnOneEdgeMayHoldIt()
    {
        Assert.True(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Arg(0), Branch(CilOperation.Branch, 5), Null(), Pop(), Ret()]).Escaped);
        Assert.True(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Null(), Branch(CilOperation.Branch, 5), Arg(0), Pop(), Ret()]).Escaped);
        Assert.False(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Null(), Branch(CilOperation.Branch, 5), Null(), Pop(), Ret()]).Escaped);
    }

    // local = null; while (b) local = this; then local is popped: the loop's back edge brings the object to its head,
    // and the next pass meets a local that already may hold it.
    [Fact]
    public void ALocalTheLoopGivesTheObjectMayHoldItAtTheHead()
    {
        Assert.True(Run([Null(), StoreLocal(0), Arg(1), Branch(CilOperation.BranchIfFalse, 7), Arg(0), StoreLocal(0),
            Branch(CilOperation.Branch, 2), LoadLocal(0), Pop(), Ret()], locals: [Object]).Escaped);
        Assert.False(Run([Null(), StoreLocal(0), Arg(1), Branch(CilOperation.BranchIfFalse, 7), Null(), StoreLocal(0),
            Branch(CilOperation.Branch, 2), LoadLocal(0), Pop(), Ret()], locals: [Object]).Escaped);
    }

    // The step leaves nothing for ldarg.2 on one edge. The branch's target arm reaches the join first and the entry keeps
    // its height; a later edge of another height meets over the shorter. Entered with nothing, the pop finds no operand,
    // which may be the object; entered with null, it pops null. The field set before the branch stays set either way.
    [Fact]
    public void EdgesOfDifferentHeightsMeetOverTheShorter()
    {
        var shorterFirst = Run([Call(Set), Arg(1), Branch(CilOperation.BranchIfTrue, 5), Null(), Branch(CilOperation.Branch, 6), Arg(2),
            Pop(), Ret()], eats: true);
        Assert.True(shorterFirst.Escaped);
        Assert.Equal([First], shorterFirst.Stored);
        var tallerFirst = Run([Call(Set), Arg(1), Branch(CilOperation.BranchIfTrue, 5), Arg(2), Branch(CilOperation.Branch, 6), Null(),
            Pop(), Ret()], eats: true);
        Assert.False(tallerFirst.Escaped);
        Assert.Equal([First], tallerFirst.Stored);
    }

    // A catch handler starts with no field set, whatever the try set: one that does not set the field loses it.
    [Fact]
    public void AHandlerStartsWithNoFieldSet()
    {
        CilExceptionRegion[] skips = [new(CilExceptionRegionKind.Catch, 0, 2, 2, 2, Exception, null)];
        Assert.Empty(Run([Call(Set), Branch(CilOperation.Leave, 4), Pop(), Branch(CilOperation.Leave, 4), Ret()], regions: skips).Stored);
        CilExceptionRegion[] sets = [new(CilExceptionRegionKind.Catch, 0, 2, 2, 3, Exception, null)];
        Assert.Equal([First], Run([Call(Set), Branch(CilOperation.Leave, 5), Pop(), Call(Set), Branch(CilOperation.Leave, 5), Ret()],
            regions: sets).Stored);
    }

    // A filter and the handler behind it each start with no field set.
    [Fact]
    public void AFilterAndItsHandlerStartWithNoFieldSet()
    {
        CilExceptionRegion[] regions = [new(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2)];
        Assert.Empty(Run([Call(Set), Branch(CilOperation.Leave, 7), Pop(), Int(1), (CilOperation.EndFilter, null), Pop(),
            Branch(CilOperation.Leave, 7), Ret()], regions: regions).Stored);
    }

    // A try nothing reaches: its handler has no stack, and the walk leaves it unread.
    [Fact]
    public void AHandlerNothingReachesIsNotRead() =>
        Assert.Equal([First], Run([Call(Set), Ret(), Nop(), Branch(CilOperation.Leave, 6), Pop(), Branch(CilOperation.Leave, 6), Ret()],
            regions: [new(CilExceptionRegionKind.Catch, 2, 2, 4, 2, Exception, null)]).Stored);

    // A local the try gives the object, twice: the handler may find the object in it.
    [Fact]
    public void AHandlerMayFindTheObjectInALocalTheTryGaveIt()
    {
        CilExceptionRegion[] regions = [new(CilExceptionRegionKind.Catch, 0, 5, 5, 4, Exception, null)];
        Assert.True(Run([Arg(0), StoreLocal(0), Arg(0), StoreLocal(0), Branch(CilOperation.Leave, 9), Pop(), LoadLocal(0), Pop(),
            Branch(CilOperation.Leave, 9), Ret()], locals: [Object], regions: regions).Escaped);
        Assert.False(Run([Arg(0), StoreLocal(0), Arg(0), StoreLocal(0), Branch(CilOperation.Leave, 9), Pop(), Nop(), Nop(),
            Branch(CilOperation.Leave, 9), Ret()], locals: [Object], regions: regions).Escaped);
    }

    [Fact]
    public void ADuplicatedObjectIsTheObject()
    {
        Assert.True(Run([Arg(0), Dup(), Pop(), Pop(), Ret()]).Escaped);
        Assert.False(Run([Null(), Dup(), Pop(), Pop(), Ret()]).Escaped);
    }

    // A comparing branch pops both values it compares: the object under them is popped next.
    [Fact]
    public void AComparingBranchPopsBothValues() =>
        Assert.True(Run([Arg(0), Arg(1), Arg(1), Branch(CilOperation.BranchIfEqual, 4), Pop(), Ret()]).Escaped);

    // A constructor that throws abandons its object: a throwing path fails nothing, and only a throw of the object
    // itself shows it.
    [Fact]
    public void OnlyAThrowOfTheObjectShowsIt()
    {
        Assert.True(Run([Arg(0), (CilOperation.Throw, null)]).Escaped);
        var result = Run([Arg(1), Branch(CilOperation.BranchIfTrue, 4), New(Owner), (CilOperation.Throw, null), Call(Set), Ret()]);
        Assert.Equal([First], result.Stored);
        Assert.False(result.Escaped);
    }

    // A call nothing resolves may see the object, in the middle of a block or at its end.
    [Fact]
    public void AnInstructionOfUnknownEffectShowsTheObject()
    {
        var result = Run([Call(Unknown), Call(Set), Ret()]);
        Assert.True(result.Escaped);
        Assert.Empty(result.Stored);
        Assert.True(Run([Arg(1), Branch(CilOperation.BranchIfTrue, 3), Call(Unknown), Ret()]).Escaped);
    }

    // The step left nothing for ldarg.2, so the pop finds fewer values than it takes.
    [Fact]
    public void AnInstructionTakingMoreThanTheWalkHoldsShowsTheObject() =>
        Assert.True(Run([Arg(2), Pop(), Ret()], eats: true).Escaped);

    private static ConstructorFieldFlowResult Run(Code[] code, CliTypeIdentity[]? locals = null, CilExceptionRegion[]? regions = null,
        bool eats = false) =>
        Walk().Walk(Body(Branching, code, locals, regions), [First], new Script(eats));

    private static Code Nop() => (CilOperation.Nop, null);

    private static ConstructorFieldWalk Walk() =>
        new(new StackEffectResolver(new Calls()), new Calls(), new UnsetFieldFailer(), new ConstructorEscapeRecorder(new UnsetFieldFailer()));

    // ldarg.0 is the object, a call of Set stores First, the locals go through the reading; with eats, ldarg.2 leaves
    // nothing. The walk reads the rest.
    private sealed class Script(bool eats = false) : IConstructorInstructionStep
    {
        public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState reading)
        {
            switch (instruction.Operation, instruction.Operand)
            {
                case (CilOperation.LoadArgument, CilOperand.Index { Value: 0 }):
                    reading.Stack.Add(ConstructorValue.This);
                    return true;
                case (CilOperation.LoadArgument, CilOperand.Index { Value: 2 }) when eats:
                    return true;
                case (CilOperation.LoadLocal, CilOperand.Index { Value: var local }):
                    reading.Stack.Add(reading.Locals[local]);
                    return true;
                case (CilOperation.StoreLocal, CilOperand.Index { Value: var local }):
                    reading.Locals[local] = reading.Stack[^1];
                    reading.Stack.RemoveAt(reading.Stack.Count - 1);
                    if (reading.Locals[local] != ConstructorValue.Other) reading.SpilledLocals.Add(local);
                    return true;
                case (CilOperation.Call, _) when callee == Set:
                    reading.Stored[reading.Fields[First]] = true;
                    return true;
                default:
                    return false;
            }
        }
    }

    private sealed class Recording(Func<CilOperation, bool> reads) : IConstructorInstructionStep
    {
        public List<(CilOperation Operation, MethodInstanceModel? Callee)> Offered { get; } = [];

        public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState reading)
        {
            Offered.Add((instruction.Operation, callee));
            return reads(instruction.Operation);
        }
    }
}
