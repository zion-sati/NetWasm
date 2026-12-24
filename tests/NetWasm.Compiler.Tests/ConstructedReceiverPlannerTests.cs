// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The planner over in-memory bodies, for the IL that C# never writes: a this that is
// stored or exposed, a slot read before its one store, a store that does not
// dominate the read, a block whose stacks it cannot follow, and the receiver kinds.
public sealed class ConstructedReceiverPlannerTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Integer = CliValueKind.I4;

    private static readonly AssemblyIdentity Assembly = new("ConstructedReceiverUnitTests");
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly MethodInstanceModel Constructor = Method(0x06000002, ".ctor", Box, CliValueKind.Void);
    private static readonly MethodInstanceModel PairConstructor = Method(0x06000003, ".ctor", Pair, CliValueKind.Void);
    private static readonly MethodInstanceModel Set = Method(0x06000004, "Set", Box, CliValueKind.Void, Integer);
    private static readonly MethodInstanceModel Owner = Method(0x06000005, "Run", Box, CliValueKind.Void, Integer);
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));
    private static readonly CilOperand None = new CilOperand.None();

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AProvenThisCountsOnlyWhileTheCallerSaysSo(bool thisIsNonNull, bool proven)
    {
        // ldarg.0; ldc.i4 1; stfld; ret
        var flow = Flow([(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.StoreField, Field), (CilOperation.Return, None)], [[], [Reference], [Reference, Integer], []]);

        Assert.Equal(proven, Plan(flow, thisIsNonNull).Contains(2));
    }

    // A this the method stores to or exposes by address may no longer be the object it was given.
    [Theory]
    [InlineData(CilOperation.LoadArgumentAddress)]
    [InlineData(CilOperation.StoreArgument)]
    public void AThisTheMethodStoresOrExposesIsNotProven(CilOperation change)
    {
        // ldarga.0; pop (or ldnull; starg.0); ldarg.0; ldc.i4 1; stfld; ret
        var first = change == CilOperation.StoreArgument
            ? (CilOperation.LoadNull, None)
            : (change, new CilOperand.Index(0));
        var second = change == CilOperation.StoreArgument
            ? (change, new CilOperand.Index(0))
            : (CilOperation.Pop, None);
        var flow = Flow([first, second, (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreField, Field), (CilOperation.Return, None)],
            [[], [change == CilOperation.StoreArgument ? Reference : CliValueKind.ManagedAddress], [], [Reference],
                [Reference, Integer], []]);

        Assert.Empty(Plan(flow, thisIsNonNull: true));
    }

    // newobj; ldflda; pop: the address of a field of a new object, and a direct
    // constructor call on one, as IL may make to run a constructor again.
    [Fact]
    public void FieldAddressesAndDirectConstructorCallsOfANewObjectAreProven()
    {
        var flow = Flow([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Duplicate, None),
            (CilOperation.LoadFieldAddress, Field), (CilOperation.Pop, None),
            (CilOperation.Call, new CilOperand.MethodInstance(Constructor)), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference, CliValueKind.ManagedAddress], [Reference], []]);

        Assert.Equal([2, 4], Plan(flow, thisIsNonNull: false).Order());
    }

    // A callvirt's object lies beneath its arguments.
    [Fact]
    public void ACallvirtOnANewObjectIsProvenBeneathItsArguments()
    {
        // newobj; ldc.i4 1; callvirt Set(int); ret
        var flow = Flow([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Set)),
            (CilOperation.Return, None)], [[], [Reference], [Reference, Integer], []]);

        Assert.Equal([2], Plan(flow, thisIsNonNull: false));
    }

    // A value type's newobj makes a value, and its field accesses take an address.
    [Fact]
    public void AValueTypeConstructionIsNoObject()
    {
        // ldloca.0; ldfld; pop; newobj Pair; pop; ret
        var flow = Flow([(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), (CilOperation.LoadField, Field),
            (CilOperation.Pop, None), (CilOperation.NewObject, new CilOperand.MethodInstance(PairConstructor)),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [CliValueKind.ManagedAddress], [Integer], [], [CliValueKind.ValueType], []]);

        Assert.Empty(Plan(flow, thisIsNonNull: false));
    }

    // A value loaded from the slot before its one store, still on the stack or read
    // after it in the same block, is the one the block entered with.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASlotReadBeforeItsOneStoreIsNotProven(bool keptOnStack)
    {
        // ldloc.0; ldfld; pop; newobj; stloc.0; ret  or  ldloc.0; newobj; stloc.0; ldfld; pop; ret
        (CilOperation, CilOperand)[] code = keptOnStack
            ? [(CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)),
                (CilOperation.StoreLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
                (CilOperation.Return, None)]
            : [(CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
                (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.Return, None)];
        ImmutableArray<CliValueKind>[] stacks = keptOnStack
            ? [[], [Reference], [Reference, Reference], [Reference], [Integer], []]
            : [[], [Reference], [Integer], [], [Reference], []];

        Assert.Empty(Plan(Flow(code, stacks), thisIsNonNull: false));
    }

    // The slot's one store proves reads in the blocks it dominates and no others.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASlotStoredOnceProvesTheReadsItsBlockDominates(bool storeFirst)
    {
        // Dominating: newobj; stloc.0; ldarg.1; brfalse 6; ldloc.0; ldfld; pop; ret
        // Not: ldarg.1; brfalse 4; newobj; stloc.0; ldloc.0; ldfld; pop; ret
        (CilOperation, CilOperand)[] code = storeFirst
            ? [(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
                (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
                (CilOperation.Return, None)]
            : [(CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
                (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
                (CilOperation.Return, None)];
        ImmutableArray<CliValueKind>[] stacks = storeFirst
            ? [[], [Reference], [], [Integer], [], [Reference], [Integer], []]
            : [[], [Integer], [], [Reference], [], [Reference], [Integer], []];

        Assert.Equal(storeFirst, Plan(Flow(code, stacks), thisIsNonNull: false).Contains(5));
    }

    // Without an entry stack, or across an instruction it does not follow, the
    // planner no longer knows what the stack holds.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnknownStacksProveNothing(bool missingStack)
    {
        // newobj; dup; ldvirtftn (unfollowed) or ldc.i4; pop; ldc.i4 1; stfld; ret
        var flow = Flow([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Duplicate, None),
            missingStack ? (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)) : (CilOperation.LoadVirtualFunction, new CilOperand.MethodInstance(Set)),
            (CilOperation.Pop, None), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreField, Field),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference, Reference, missingStack ? Integer : CliValueKind.NativeInt],
                [Reference, Reference], [Reference, Reference, Integer], [Reference], []],
            omitted: missingStack ? 2 : null);

        Assert.DoesNotContain(5, Plan(flow, thisIsNonNull: false));
    }

    // In a method with protected blocks the slot's one store proves the reads its block dominates, inside the try too,
    // but not in the try's handler, which control enters from wherever the try throws, before the store as well: the
    // handler's first block is a root of the dominance even when a loop in the handler branches back to it.
    [Fact]
    public void AMethodWithExceptionHandlersProvesWhatTheStoreDominatesButNotInAHandler()
    {
        // try { 0 newobj; 1 stloc.0; 2 ldarg.1; 3 brfalse 7; 4 ldloc.0; 5 ldfld; 6 pop; 7 leave 14 }
        // finally { 8 ldloc.0; 9 ldfld; 10 pop; 11 ldarg.1; 12 brtrue 8; 13 endfinally } 14 ret
        var flow = Flow([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
            (CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
            (CilOperation.Leave, new CilOperand.BranchTarget(14)),
            (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            (CilOperation.EndFinally, None), (CilOperation.Return, None)],
            [[], [Reference], [], [Integer], [], [Reference], [Integer], [], [], [Reference], [Integer], [], [Integer], [], []],
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 8, 8, 6, null, null)]);

        var plan = Plan(flow, thisIsNonNull: false);

        Assert.Contains(5, plan);
        Assert.DoesNotContain(9, plan);
    }

    // A receiver pushed before an argument with branches in it, as an inlined range check leaves, reaches the access
    // after them with the origin it had: the new object its block stored, or a load that a store in a dominating
    // block precedes.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReceiverCarriedAcrossItsArgumentsBranchesKeepsItsProof(bool storedByTheLoadingBlock)
    {
        // newobj; stloc.0; [br next;] ldloc.0; ldarg.1; brfalse a; ldc.i4 1; br b; a: ldc.i4 2; b: stfld; ret
        (CilOperation, CilOperand)[] prefix = storedByTheLoadingBlock
            ? [(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0))]
            : [(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.Branch, new CilOperand.BranchTarget(3))];
        var start = prefix.Length;
        (CilOperation, CilOperand)[] code = [.. prefix,
            (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadArgument, new CilOperand.Index(1)),
            (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(start + 5)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.Branch, new CilOperand.BranchTarget(start + 6)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            (CilOperation.StoreField, Field), (CilOperation.Return, None)];
        ImmutableArray<CliValueKind>[] prefixStacks = storedByTheLoadingBlock ? [[], [Reference]] : [[], [Reference], []];
        ImmutableArray<CliValueKind>[] stacks = [.. prefixStacks,
            [], [Reference], [Reference, Integer], [Reference], [Reference, Integer], [Reference], [Reference, Integer], []];

        Assert.Contains(start + 6, Plan(Flow(code, stacks), thisIsNonNull: false));
    }

    // A value loaded before the slot's one store and carried past it still holds what the slot held before: the store
    // makes it unknown, though its block dominates the access.
    [Fact]
    public void AValueLoadedBeforeAStoreOnItsWayIsNotProven()
    {
        // ldloc.0; br 2; newobj; stloc.0; br 5; ldfld; pop; ret
        var flow = Flow([(CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.Branch, new CilOperand.BranchTarget(2)),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
            (CilOperation.Branch, new CilOperand.BranchTarget(5)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
            (CilOperation.Return, None)],
            [[], [Reference], [Reference], [Reference, Reference], [Reference], [Reference], [Integer], []]);

        Assert.DoesNotContain(5, Plan(flow, thisIsNonNull: false));
    }

    // Where branches join, a value is proven only when every predecessor left a proven one in its place.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AJoinProvesOnlyWhatEveryPredecessorAgreesOn(bool bothConstruct)
    {
        // ldarg.1; brfalse 4; newobj; br 5; newobj or ldnull; ldfld; pop; ret
        var flow = Flow([(CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Branch, new CilOperand.BranchTarget(5)),
            bothConstruct ? (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)) : (CilOperation.LoadNull, None),
            (CilOperation.LoadField, Field), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Integer], [], [Reference], [], [Reference], [Integer], []]);

        Assert.Equal(bothConstruct, Plan(flow, thisIsNonNull: false).Contains(5));
    }

    // A loop's back edge reaches its header after the header is planned, so a value the header's stack carries is unknown.
    [Fact]
    public void ABackEdgeLeavesTheStackUnknown()
    {
        // newobj; br 2; ldarg.1; brtrue 2; ldfld; pop; ret
        var flow = Flow([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Branch, new CilOperand.BranchTarget(2)),
            (CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            (CilOperation.LoadField, Field), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Reference], [Reference], [Reference, Integer], [Reference], [Integer], []]);

        Assert.DoesNotContain(4, Plan(flow, thisIsNonNull: false));
    }

    [Fact]
    public void RejectsMissingInput() => Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, thisIsNonNull: false));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RequiresEveryActor(int missing)
    {
        var calls = new Calls();

        Assert.Throws<ArgumentNullException>(() => new ConstructedReceiverPlanner(
            missing == 0 ? null! : new ReceiverSlotScanner(new AddressTakenVariableFinder()),
            missing == 1 ? null! : new ReceiverBlockOrderer(),
            missing == 2 ? null! : new ReceiverBlockScanner(new EntryOriginMerger(), new ReceiverDepthReader(calls),
                new OriginTransfer(new StackEffectResolver(calls), calls)),
            missing == 3 ? null! : new DominatingStoreProver(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()))));
    }

    internal static MethodInstanceModel Method(
        int token, string name, CliTypeIdentity type, CliValueKind returns, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            false, signature, 1), type, [], signature);
    }

    private static ImmutableHashSet<int> Plan(ValidatedControlFlowGraph flow, bool thisIsNonNull) =>
        Planner().Plan(flow, thisIsNonNull);

    private static IConstructedReceiverPlanner Planner()
    {
        var calls = new Calls();
        return ConstructedReceiverPlannerFactory.Create(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            new StackEffectResolver(calls), calls);
    }

    private static ValidatedControlFlowGraph Flow(
        (CilOperation Operation, CilOperand Operand)[] code,
        ImmutableArray<CliValueKind>[] stacks,
        int? omitted = null,
        ImmutableArray<CilExceptionRegion> regions = default)
    {
        var body = new CilMethodBody(Owner.Definition, 4, [Reference],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = Owner,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.Select((stack, offset) => (stack, offset)).Where(entry => entry.offset != omitted)
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack));
    }

    // Resolves each method operand to its method instance.
    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                ? (instruction.Operand as CilOperand.MethodInstance)?.Value
                : null;
    }
}
