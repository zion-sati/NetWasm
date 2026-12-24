// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The analysis over in-memory bodies: where an index a local or argument holds is below the length of the array another
// holds.
public sealed class ArrayIndexBoundsAnalysisComposedTests
{
    private const CliValueKind Address = CliValueKind.ManagedAddress;
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Integer = CliValueKind.I4;
    private const CliValueKind Native = CliValueKind.NativeInt;
    private const CliValueKind Long = CliValueKind.I8;

    private static readonly AssemblyIdentity Assembly = new("ArrayIndexBoundsUnitTests");
    private static readonly CliTypeIdentity Type = CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false);
    private static readonly MethodInstanceModel Owner = Method(0x06000001, "Run", CliValueKind.Void);
    private static readonly MethodInstanceModel Identity = Method(0x06000002, "Identity", Integer, Integer);
    private static readonly CilOperand None = new CilOperand.None();
    // The index in local 1 below the length of the array in argument 0.
    private static readonly ArrayIndexBound Bound = new((true, 0), (false, 1));
    // The index in argument 1 below the length of the array in argument 0.
    private static readonly ArrayIndexBound ArgumentBound = new((true, 0), (true, 1));

    // How a body that reads the bound at offset 17 differs from the one that bounds it there (BoundedRead).
    public enum Shape
    {
        // index in local 1 (stored from argument 1), array in argument 0: bge.un past the read.
        Guarded,
        // blt.un to the read.
        GuardedWhenTaken,
        // array.Length first: ble.un past the read.
        LengthFirst,
        // array.Length first: bgt.un to the read.
        LengthFirstWhenTaken,
        // The branch goes to the read when the index is out of bounds.
        OutOfBoundsEdge,
        // A signed comparison, which a negative index passes.
        SignedComparison,
        // The index is stored between the branch and the read.
        IndexStoredAfter,
        // The array is stored between the branch and the read.
        ArrayStoredAfter,
        // The array is stored after the branch read its length and before the branch.
        ArrayStoredBeforeBranch,
        // The method takes the index's address.
        IndexExposed,
        // The read is reached also from a path without the branch.
        UnguardedJoin,
    }

    [Theory]
    [InlineData(Shape.Guarded, true)]
    [InlineData(Shape.GuardedWhenTaken, true)]
    [InlineData(Shape.LengthFirst, true)]
    [InlineData(Shape.LengthFirstWhenTaken, true)]
    [InlineData(Shape.OutOfBoundsEdge, false)]
    [InlineData(Shape.SignedComparison, false)]
    [InlineData(Shape.IndexStoredAfter, false)]
    [InlineData(Shape.ArrayStoredAfter, false)]
    [InlineData(Shape.ArrayStoredBeforeBranch, false)]
    [InlineData(Shape.IndexExposed, false)]
    [InlineData(Shape.UnguardedJoin, false)]
    public void ABranchBoundsAnIndexAlongItsInBoundsEdgeUntilEitherSlotIsStored(Shape shape, bool holds)
    {
        var bounds = BoundsAt(BoundedRead(shape), 17);

        Assert.Equal(holds, bounds[17].Contains(Bound));
        Assert.Equal(holds ? 1 : 0, bounds[17].Count);
    }

    // Within its block a store ends a bound only from the next instruction on.
    [Fact]
    public void AStoreEndsABoundFromTheNextInstruction()
    {
        var bounds = BoundsAt(BoundedRead(Shape.IndexStoredAfter), 12, 13, 14);

        Assert.Contains(Bound, bounds[12]);
        Assert.Contains(Bound, bounds[13]);
        Assert.Empty(bounds[14]);
    }

    // A bound holds around a loop whose body stores neither slot; where the body stores the index, not even at its head.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ABoundIsKeptAroundALoopOnlyWhileItsSlotsAreNotStored(bool storedInLoop, bool holds)
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 10; 5 (ldarg.2; starg.1 or nop; nop); 7 ldarg.2; 8 brtrue 5;
        // 9 nop; 10 ret
        var flow = Flow(
        [
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(10), [Integer, Integer]),
            storedInLoop ? (CilOperation.LoadArgument, Index(2), []) : (CilOperation.Nop, None, []),
            storedInLoop ? (CilOperation.StoreArgument, Index(1), [Integer]) : (CilOperation.Nop, None, []),
            (CilOperation.LoadArgument, Index(2), []), (CilOperation.BranchIfTrue, Target(5), [Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);

        var bounds = BoundsAt(flow, 5, 7, 9, 10);

        Assert.Equal(holds, bounds[5].Contains(ArgumentBound));
        Assert.Equal(holds, bounds[7].Contains(ArgumentBound));
        Assert.Equal(holds, bounds[9].Contains(ArgumentBound));
        Assert.Empty(bounds[10]);
    }

    // Control enters a finally from wherever its protected block leaves, so it starts with no bound, and a leave's target
    // is entered from the finally's end too: a finally that stores the index ends the bound.
    [Fact]
    public void ABoundDoesNotReachIntoAFinallyOrPastIt()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 11; try { 5 leave 9 } finally { 6 ldarg.2; 7 starg.1; 8 endfinally }
        // 9 nop; 10 nop; 11 ret
        var flow = Flow(
        [
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(11), [Integer, Integer]),
            (CilOperation.Leave, Target(9), []),
            (CilOperation.LoadArgument, Index(2), []), (CilOperation.StoreArgument, Index(1), [Integer]), (CilOperation.EndFinally, None, []),
            (CilOperation.Nop, None, []), (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Finally, 5, 1, 6, 3, null, null)]);

        var bounds = BoundsAt(flow, 5, 6, 9);

        Assert.Contains(ArgumentBound, bounds[5]);
        Assert.Empty(bounds[6]);
        Assert.Empty(bounds[9]);
    }

    // Control enters a filter, and its handler, from wherever the protected block throws.
    [Fact]
    public void ABoundDoesNotReachIntoAFilterOrItsHandler()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 13; try { 5 leave 13 } filter { 6 pop; 7 ldc.i4 1; 8 endfilter }
        // handler { 9 pop; 10 nop; 11 leave 13 } 12 nop; 13 ret
        var flow = Flow(
        [
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(13), [Integer, Integer]),
            (CilOperation.Leave, Target(13), []),
            (CilOperation.Pop, None, [Reference]), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1), []),
            (CilOperation.EndFilter, None, [Integer]),
            (CilOperation.Pop, None, [Reference]), (CilOperation.Nop, None, []), (CilOperation.Leave, Target(13), []),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Filter, 5, 1, 9, 3, null, 6)]);

        var bounds = BoundsAt(flow, 5, 7, 10);

        Assert.Contains(ArgumentBound, bounds[5]);
        Assert.Empty(bounds[7]);
        Assert.Empty(bounds[10]);
    }

    // A filter's first block starts with no bound even when a branch within the filter also enters it, and a guard in
    // the filter bounds the index after it.
    [Fact]
    public void AFilterThatBranchesBackToItsStartStartsWithNoBoundAndKeepsItsOwnGuard()
    {
        // try { 0 leave 13 } filter { 1 ldarg.1; 2 ldarg.0; 3 ldlen; 4 conv.i4; 5 bge.un 1; 6 nop; 7 pop; 8 ldc.i4 1;
        // 9 endfilter } handler { 10 pop; 11 leave 13 } 12 nop; 13 ret
        var flow = Flow(
        [
            (CilOperation.Leave, Target(13), []),
            (CilOperation.LoadArgument, Index(1), [Reference]), (CilOperation.LoadArgument, Index(0), [Reference, Integer]),
            (CilOperation.LoadArrayLength, None, [Reference, Integer, Reference]),
            (CilOperation.ConvertInt32, None, [Reference, Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(1), [Reference, Integer, Integer]),
            (CilOperation.Nop, None, [Reference]), (CilOperation.Pop, None, [Reference]),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1), []), (CilOperation.EndFilter, None, [Integer]),
            (CilOperation.Pop, None, [Reference]), (CilOperation.Leave, Target(13), []),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 1, 10, 2, null, 1)]);

        var bounds = BoundsAt(flow, 1, 6, 11);

        Assert.Empty(bounds[1]);
        Assert.Equal(ArgumentBound, Assert.Single(bounds[6]));
        Assert.Empty(bounds[11]);
    }

    // Only a branch on an int32 or native int index read from a slot and a length read from a slot's array bounds an
    // index, and only where its edges go to different blocks.
    [Theory]
    [MemberData(nameof(Unbounded))]
    public void OtherBranchesBoundNothing((CilOperation, CilOperand, ImmutableArray<CliValueKind>)[] code)
    {
        var bounds = BoundsAt(Flow(code), code.Length - 2);

        Assert.Empty(bounds[code.Length - 2]);
    }

    public static TheoryData<(CilOperation, CilOperand, ImmutableArray<CliValueKind>)[]> Unbounded()
    {
        var data = new TheoryData<(CilOperation, CilOperand, ImmutableArray<CliValueKind>)[]>();
        // A long index and length: ldarg.1; ldarg.0; ldlen; conv.i8; bge.un 6; nop; ret
        data.Add(Guard((CilOperation.LoadArgument, Index(1), []), (CilOperation.ConvertInt64, None, [Long, Native]), [Long, Long]));
        // An address, which the validated stack lets a native int meet: ldloc.0; ldarg.0; ldlen; conv.i; bge.un 6; nop; ret
        data.Add(Guard((CilOperation.LoadLocal, Index(0), []), (CilOperation.ConvertNativeInt, None, [Address, Native]),
            [Address, Native]));
        // A constant index: ldc.i4 3; ldarg.0; ldlen; conv.i4; bge.un 6; nop; ret
        data.Add(Guard((CilOperation.LoadInt32, new CilOperand.ConstantI4(3), []), (CilOperation.ConvertInt32, None, [Integer, Native]),
            [Integer, Integer]));
        // Both edges to the next instruction: ldarg.1; ldarg.0; ldlen; conv.i4; bge.un 5; nop; ret
        data.Add([
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(5), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);
        // The length of an array no slot holds: ldarg.1; ldnull; ldlen; conv.i4; bge.un 6; nop; ret
        data.Add([
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadNull, None, [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(6), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);
        // A slot's value compared with another: ldarg.1; ldarg.2; bge.un 4; nop; ret
        data.Add([
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(2), [Integer]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(4), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);
        // A call's result: ldarg.1; call Identity; ldarg.0; ldlen; conv.i4; bge.un 7; nop; ret
        data.Add([
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.Call, new CilOperand.MethodInstance(Identity), [Integer]),
            (CilOperation.LoadArgument, Index(0), [Integer]), (CilOperation.LoadArrayLength, None, [Integer, Reference]),
            (CilOperation.ConvertInt32, None, [Integer, Native]), (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(7), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);
        // Operands an instruction this does not follow pushed: ldarg.1; ldarg.0; ldlen; call (unresolved); bge.un 6; nop; ret
        data.Add([
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.Call, Index(0), [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(6), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ]);
        // An unconditional branch to the next block: br 1; nop; ret
        data.Add([(CilOperation.Branch, Target(1), []), (CilOperation.Nop, None, []), (CilOperation.Return, None, [])]);
        return data;
    }

    // A dup carries a slot's value; an instruction whose effect is unknown ends what the block's stack says, after which
    // the stack the next instruction starts with is followed again.
    [Fact]
    public void TheStackIsFollowedThroughADupAndPastAnUnknownInstruction()
    {
        // 0 call (unresolved); 1 pop; 2 ldarg.1; 3 dup; 4 pop; 5 ldarg.0; 6 ldlen; 7 conv.i4; 8 bge.un 11; 9 nop; 10 ret; 11 ret
        var flow = Flow(
        [
            (CilOperation.Call, Index(0), []), (CilOperation.Pop, None, [Integer]),
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.Duplicate, None, [Integer]), (CilOperation.Pop, None, [Integer, Integer]),
            (CilOperation.LoadArgument, Index(0), [Integer]), (CilOperation.LoadArrayLength, None, [Integer, Reference]),
            (CilOperation.ConvertInt32, None, [Integer, Native]), (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(11), [Integer, Integer]),
            (CilOperation.Nop, None, []), (CilOperation.Return, None, []), (CilOperation.Return, None, []),
        ]);

        Assert.Equal(ArgumentBound, Assert.Single(BoundsAt(flow, 9)[9]));
    }

    // A method's first block begins with no bound, even where a branch returns to it.
    [Fact]
    public void TheEntryBeginsWithNoBound()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 blt.un 0; 5 ret
        var flow = Flow(
        [
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfLessThanUnsigned, Target(0), [Integer, Integer]), (CilOperation.Return, None, []),
        ]);

        Assert.Empty(BoundsAt(flow, 0)[0]);
    }

    // No offsets asks nothing; an offset in a block the method never reaches gets no answer.
    [Fact]
    public void AnswersOnlyForReachedInstructionsAskedAbout()
    {
        Assert.Empty(BoundsAt(BoundedRead(Shape.Guarded)));

        // 0 ret; 1 ret: offset 1 is never reached.
        var bounds = BoundsAt(Flow([(CilOperation.Return, None, []), (CilOperation.Return, None, [])]), 0, 1);
        Assert.Equal(0, Assert.Single(bounds.Keys));
        Assert.Empty(bounds[0]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => ArrayIndexBoundsAnalysisFactory.Create(null!));
        Assert.Throws<ArgumentNullException>(() => Analysis().BoundsAt(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Analysis().BoundsAt(BoundedRead(Shape.Guarded), null!));
    }

    private static IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph flow, params int[] offsets) =>
        Analysis().BoundsAt(flow, offsets.ToHashSet());

    // index; ldarg.0; ldlen; conversion; bge.un 6; nop; ret
    private static (CilOperation, CilOperand, ImmutableArray<CliValueKind>)[] Guard(
        (CilOperation, CilOperand, ImmutableArray<CliValueKind>) index,
        (CilOperation, CilOperand, ImmutableArray<CliValueKind>) conversion,
        ImmutableArray<CliValueKind> compared)
    {
        var kind = compared[0];
        return
        [
            index, (CilOperation.LoadArgument, Index(0), [kind]), (CilOperation.LoadArrayLength, None, [kind, Reference]), conversion,
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, Target(6), compared), (CilOperation.Nop, None, []),
            (CilOperation.Return, None, []),
        ];
    }

    private static ValidatedControlFlowGraph BoundedRead(Shape shape)
    {
        // 0 ldarg.1; 1 stloc.1 (or, unguarded, ldarg.2; brtrue 12); 2 (ldloc.1; ldarg.0; ldlen; conv.i4 or, length first,
        // ldarg.0; ldlen; conv.i4; ldloc.1); 6 nop or ldarg.2; 7 nop or starg.0; 8 the branch: past the read to 20, or
        // (taken, or out of bounds) to 12; 9 ldc.i4 0 (or br 20); 10 pop (or nop); 11 nop; 12 nop, ldarg.2 or ldloca.1;
        // 13 nop, stloc.1, starg.0 or pop; 14 to 19 nop, the bound read at 17; 20 ret
        var lengthFirst = shape is Shape.LengthFirst or Shape.LengthFirstWhenTaken;
        (CilOperation, CilOperand, ImmutableArray<CliValueKind>)[] compared = lengthFirst
            ?
            [
                (CilOperation.LoadArgument, Index(0), []), (CilOperation.LoadArrayLength, None, [Reference]),
                (CilOperation.ConvertInt32, None, [Native]), (CilOperation.LoadLocal, Index(1), [Integer]),
            ]
            :
            [
                (CilOperation.LoadLocal, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
                (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            ];
        var past = Target(20);
        var read = Target(12);
        var branch = shape switch
        {
            Shape.GuardedWhenTaken => (CilOperation.BranchIfLessThanUnsigned, read),
            Shape.LengthFirst => (CilOperation.BranchIfLessThanOrEqualUnsigned, past),
            Shape.LengthFirstWhenTaken => (CilOperation.BranchIfGreaterThanUnsigned, read),
            Shape.OutOfBoundsEdge => (CilOperation.BranchIfGreaterThanOrEqualUnsigned, read),
            Shape.SignedComparison => (CilOperation.BranchIfGreaterThanOrEqualSigned, past),
            _ => (CilOperation.BranchIfGreaterThanOrEqualUnsigned, past),
        };
        // Where the branch is taken to the read, the fall-through leaves for the return.
        var takenToRead = shape is Shape.GuardedWhenTaken or Shape.LengthFirstWhenTaken or Shape.OutOfBoundsEdge;
        var storedBefore = shape == Shape.ArrayStoredBeforeBranch;
        ImmutableArray<CliValueKind> operands = [Integer, Integer];
        (CilOperation, CilOperand, ImmutableArray<CliValueKind>)[] code =
        [
            shape == Shape.UnguardedJoin ? (CilOperation.LoadArgument, Index(2), []) : (CilOperation.LoadArgument, Index(1), []),
            shape == Shape.UnguardedJoin ? (CilOperation.BranchIfTrue, read, [Integer]) : (CilOperation.StoreLocal, Index(1), [Integer]),
            .. compared,
            storedBefore ? (CilOperation.LoadArgument, Index(2), operands) : (CilOperation.Nop, None, operands),
            storedBefore ? (CilOperation.StoreArgument, Index(0), [Integer, Integer, Reference]) : (CilOperation.Nop, None, operands),
            (branch.Item1, branch.Item2, operands),
            takenToRead ? (CilOperation.Branch, past, []) : (CilOperation.LoadInt32, new CilOperand.ConstantI4(0), []),
            takenToRead ? (CilOperation.Nop, None, []) : (CilOperation.Pop, None, [Integer]),
            (CilOperation.Nop, None, []),
            shape switch
            {
                Shape.IndexStoredAfter or Shape.ArrayStoredAfter => (CilOperation.LoadArgument, Index(2), []),
                Shape.IndexExposed => (CilOperation.LoadLocalAddress, Index(1), []),
                _ => (CilOperation.Nop, None, []),
            },
            shape switch
            {
                Shape.IndexStoredAfter => (CilOperation.StoreLocal, Index(1), [Integer]),
                Shape.ArrayStoredAfter => (CilOperation.StoreArgument, Index(0), [Integer]),
                Shape.IndexExposed => (CilOperation.Pop, None, [Address]),
                _ => (CilOperation.Nop, None, []),
            },
            (CilOperation.Nop, None, []), (CilOperation.Nop, None, []), (CilOperation.Nop, None, []), (CilOperation.Nop, None, []),
            (CilOperation.Nop, None, []), (CilOperation.Nop, None, []), (CilOperation.Return, None, []),
        ];
        return Flow(code);
    }

    private static IArrayIndexBoundsAnalysis Analysis() => ArrayIndexBoundsAnalysisFactory.Create(new StackEffectResolver(new Calls()));

    private static ValidatedControlFlowGraph Flow(
        (CilOperation Operation, CilOperand Operand, ImmutableArray<CliValueKind> Stack)[] code,
        ImmutableArray<CilExceptionRegion> regions = default)
    {
        var body = new CilMethodBody(Owner.Definition, 4, [Address, Integer],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = Owner,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            code.Select((instruction, offset) => (instruction.Stack, offset)).ToImmutableDictionary(entry => entry.offset, entry => entry.Stack));
    }

    private static CilOperand.Index Index(int value) => new(value);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static MethodInstanceModel Method(int token, string name, CliValueKind returns, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            true, signature, 1), Type, [], signature);
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }
}
