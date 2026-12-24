// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An array initializer stores each element of the array it has just allocated, at a constant index below the constant
// length: those stores need no null or bounds check.
public sealed class FreshArrayIndexPlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilOperand Element = new CilOperand.TypeIdentity(Int32);

    [Fact]
    public void ProvesEachStoreOfAnArrayInitializer()
    {
        // new int[2] { 7, 8 }, then the array's loads at 0 and 1.
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 2).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 8)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadArrayElement, Element)
            .Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadArrayElementAddress, Element)
            .Op(CilOperation.Pop).Return();

        Assert.Equal(Offsets(code, CilOperation.StoreArrayElement, CilOperation.LoadArrayElement,
            CilOperation.LoadArrayElementAddress), Plan(code));
    }

    [Fact]
    public void ProvesTheStoresOfANestedInitializer()
    {
        // new object[1][] { new object[2] { null, null } }: the inner stores, then the outer one.
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 0)
            .Op(CilOperation.LoadInt32, 2).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadNull)
            .Op(CilOperation.StoreArrayElementReference)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadNull)
            .Op(CilOperation.StoreArrayElementReference)
            .Op(CilOperation.StoreArrayElementReference)
            .Op(CilOperation.Pop).Return();

        Assert.Equal(Offsets(code, CilOperation.StoreArrayElementReference), Plan(code));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(2, -1)]
    [InlineData(-1, 0)]
    public void LeavesAnIndexOutsideTheLengthChecked(int length, int index)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, length).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.LoadInt32, index).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Empty(Plan(code));
    }

    [Fact]
    public void LeavesAnIndexOrALengthThatIsNotAConstantChecked()
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.LoadInt32, 4).Op(CilOperation.NewArray, Element)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Empty(Plan(code));
    }

    [Fact]
    public void FollowsALocalUntilItIsStoredAgain()
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Equal([Offsets(code, CilOperation.StoreArrayElement)[0]], Plan(code));
    }

    [Fact]
    public void LeavesALocalWhoseAddressIsTakenChecked()
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element)
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Return();

        Assert.Empty(Plan(code));
    }

    [Fact]
    public void ForgetsTheLocalsAndTheStackAtABlockStart()
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element).Local(CilOperation.StoreLocal, 1)
            .Branch(CilOperation.Branch, "next")
            .Label("next")
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Empty(Plan(code));
    }

    [Fact]
    public void KnowsNothingOfValuesABlockIsEnteredWith()
    {
        // (argument != 0 ? new int[3] : new int[3])[0] = 7: the join's array is not followed.
        var code = new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "other")
            .Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element)
            .Label("join").Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Empty(Plan(code));
    }

    [Fact]
    public void SkipsABlockTheMethodNeverReaches()
    {
        var code = new CilBuilder()
            .Return()
            .Op(CilOperation.LoadInt32, 3).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element).Return();

        Assert.Empty(Plan(code));
    }

    // A call pops its arguments and pushes at most its result: the array and index below them are kept, while an
    // array the call returns is not followed.
    [Fact]
    public void KeepsWhatACallLeavesBelowItsOperands()
    {
        var instructions = new CilBuilder()
            .Op(CilOperation.LoadInt32, 2).Op(CilOperation.NewArray, Element)
            .Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Call)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.Call)
            .Op(CilOperation.LoadInt32, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, Element)
            .Op(CilOperation.Call).Return().Build();
        CliValueKind[] array = [CliValueKind.ManagedReference];
        CliValueKind[] index = [.. array, .. array, CliValueKind.I4];
        ImmutableArray<CliValueKind>[] stacks =
        [
            [], [CliValueKind.I4], [.. array], [.. array, .. array], [.. index], [.. index, CliValueKind.I4],
            [.. array], [.. array], [.. array, CliValueKind.I4], [.. array, CliValueKind.I4, CliValueKind.I4], [], [],
        ];
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(Body(instructions));
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            instructions.Select((instruction, position) => (instruction.Offset, Stack: stacks[position]))
                .ToImmutableDictionary(entry => entry.Offset, entry => entry.Stack));

        Assert.Equal([instructions[5].Offset], Planner().Plan(flow).ToArray());
    }

    [Fact]
    public void RejectsNullInput() =>
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var exposed = new Exposed([]);
        var reconciler = new Reconciler();
        var accesses = new Accesses([]);
        var tracker = new Tracker([]);

        Assert.Throws<ArgumentNullException>(() => new FreshArrayIndexPlanner(null!, reconciler, accesses, tracker));
        Assert.Throws<ArgumentNullException>(() => new FreshArrayIndexPlanner(exposed, null!, accesses, tracker));
        Assert.Throws<ArgumentNullException>(() => new FreshArrayIndexPlanner(exposed, reconciler, null!, tracker));
        Assert.Throws<ArgumentNullException>(() => new FreshArrayIndexPlanner(exposed, reconciler, accesses, null!));
    }

    // Three instructions in one block: the planner proves what the checker proves, as the tracker and the reconciler left
    // the slots.
    [Fact]
    public void ProvesTheAccessesTheCheckerProves()
    {
        var code = new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return();
        var offsets = code.Build().Select(instruction => instruction.Offset).ToArray();

        var plan = new FreshArrayIndexPlanner(new Exposed([]), new Reconciler(), new Accesses([offsets[1]]), new Tracker([]))
            .Plan(Validate(Body(code.Build())));

        Assert.Equal([offsets[1]], plan.Order());
    }

    [Fact]
    public void AsksTheFinderOnceForTheLocalsWhoseAddressIsTaken()
    {
        var code = new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return();
        var body = Body(code.Build());
        var exposed = new Exposed([4]);
        var tracker = new Tracker([]);

        new FreshArrayIndexPlanner(exposed, new Reconciler(), new Accesses([]), tracker).Plan(Validate(body));

        Assert.Equal([body], exposed.Asked);
        Assert.All(tracker.Exposed, set => Assert.Same(exposed.Set, set));
    }

    // The reconciler is told the depth of each instruction's entry stack, and whether the instruction before it had an
    // effect the tracker did not know.
    [Fact]
    public void ReconcilesEachInstructionToItsEntryDepthAfterAnUnknownEffectOnly()
    {
        var code = new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return();
        var offsets = code.Build().Select(instruction => instruction.Offset).ToArray();
        var reconciler = new Reconciler();

        new FreshArrayIndexPlanner(new Exposed([]), reconciler, new Accesses([]), new Tracker([offsets[1]]))
            .Plan(Validate(Body(code.Build())));

        Assert.Equal([(0, false), (1, false), (0, true), (1, false), (0, false)], reconciler.Asked);
    }

    // Each block starts with no slots and no locals, whatever the block before it left behind.
    [Fact]
    public void StartsEachBlockWithNoSlotsAndNoLocals()
    {
        var code = new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Branch(CilOperation.Branch, "next").Label("next")
            .Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return();
        var instructions = code.Build();
        var flow = Validate(Body(instructions));
        var leaders = flow.Graph.Blocks.Select(block => block.Instructions[0].Offset).ToArray();
        var tracker = new Tracker([]) { Leave = true };

        new FreshArrayIndexPlanner(new Exposed([]), new Reconciler(), new Accesses([]), tracker).Plan(flow);

        Assert.Equal(2, leaders.Length);
        Assert.All(leaders, leader => Assert.Equal((0, 0), tracker.Seen[leader]));
    }

    [Fact]
    public void StopsAtAnInstructionTheMethodNeverReaches()
    {
        var code = new CilBuilder().Return().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return();
        var offsets = code.Build().Select(instruction => instruction.Offset).ToArray();
        var accesses = new Accesses([]);

        new FreshArrayIndexPlanner(new Exposed([]), new Reconciler(), accesses, new Tracker([])).Plan(Validate(Body(code.Build())));

        Assert.Equal([offsets[0]], accesses.Asked);
    }

    [Fact]
    public void ThePlannersTogetherProveWhatEitherProves()
    {
        var code = new CilBuilder().Return();
        var flow = Validate(Body(code.Build()));

        Assert.Equal([1, 2, 3], new ArrayBoundsCheckEliminationPlanners([new FixedPlan([1, 2]), new FixedPlan([2, 3])])
            .Plan(flow).Order());
        Assert.Empty(new ArrayBoundsCheckEliminationPlanners([]).Plan(flow));
        Assert.Throws<ArgumentNullException>(() => new ArrayBoundsCheckEliminationPlanners(null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayBoundsCheckEliminationPlanners([]).Plan(null!));
    }

    private static int[] Plan(CilBuilder code) =>
        [.. Planner().Plan(Validate(Body(code.Build()))).Order()];

    // The planner as the compiler composes it.
    private static FreshArrayIndexPlanner Planner() => new(
        new AddressTakenLocalFinder(), new FreshArrayStackReconciler(), new FreshArrayAccessChecker(), new FreshArrayInstructionTracker());

    private static int[] Offsets(CilBuilder code, params CilOperation[] operations) =>
        [.. code.Build().Where(instruction => operations.Contains(instruction.Operation)).Select(instruction => instruction.Offset)];

    // static void Run(int argument) with an int local and an array local.
    private static CilMethodBody Body(ImmutableArray<CilInstruction> instructions) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 1),
            8, [CliValueKind.I4, CliValueKind.ManagedReference], instructions)
        { LocalSignatureTypes = [Int32, CliTypeIdentity.SzArray(Int32)] };

    private static ValidatedControlFlowGraph Validate(CilMethodBody body)
    {
        var program = new Program();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        return stacks.Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    // Reports the given locals as the ones whose address is taken, and notes the bodies it is asked about.
    private sealed class Exposed(int[] locals) : IAddressTakenLocalFinder
    {
        public List<CilMethodBody> Asked { get; } = [];

        public IReadOnlySet<int> Set { get; } = locals.ToHashSet();

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Asked.Add(body);
            return Set;
        }
    }

    // Notes the depth and the effect flag of each call, and leaves the slots as they are.
    private sealed class Reconciler : IFreshArrayStackReconciler
    {
        public List<(int Depth, bool AfterUnknownEffect)> Asked { get; } = [];

        public void Reconcile(List<FreshArrayFact> slots, int depth, bool afterUnknownEffect) => Asked.Add((depth, afterUnknownEffect));
    }

    // Proves the accesses at the given offsets, and notes each instruction it is asked about.
    private sealed class Accesses(int[] proven) : IFreshArrayAccessChecker
    {
        public List<int> Asked { get; } = [];

        public bool IsInBounds(CilInstruction instruction, List<FreshArrayFact> slots)
        {
            Asked.Add(instruction.Offset);
            return proven.Contains(instruction.Offset);
        }
    }

    // Does not know the effect of the instructions at the given offsets, notes what it is given, and, when asked to,
    // leaves a slot and a local behind.
    private sealed class Tracker(int[] unknownEffect) : IFreshArrayInstructionTracker
    {
        public bool Leave { get; init; }

        public List<IReadOnlySet<int>> Exposed { get; } = [];

        public Dictionary<int, (int Slots, int Locals)> Seen { get; } = [];

        public bool Track(CilInstruction instruction, List<FreshArrayFact> slots, Dictionary<int, int> locals, IReadOnlySet<int> exposed)
        {
            Exposed.Add(exposed);
            Seen[instruction.Offset] = (slots.Count, locals.Count);
            if (Leave)
            {
                slots.Add(FreshArrayFact.Unknown);
                locals[instruction.Offset] = 1;
            }
            return !unknownEffect.Contains(instruction.Offset);
        }
    }

    private sealed class FixedPlan(ImmutableHashSet<int> offsets) : IArrayBoundsCheckEliminationPlanner
    {
        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) => offsets;
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
