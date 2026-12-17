// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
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

        Assert.Equal([instructions[5].Offset], new FreshArrayIndexPlanner().Plan(flow).ToArray());
    }

    [Fact]
    public void RejectsNullInput() =>
        Assert.Throws<ArgumentNullException>(() => new FreshArrayIndexPlanner().Plan(null!));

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
        [.. new FreshArrayIndexPlanner().Plan(Validate(Body(code.Build()))).Order()];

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
