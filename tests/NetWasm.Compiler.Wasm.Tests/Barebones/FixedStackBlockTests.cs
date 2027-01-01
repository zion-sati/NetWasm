// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

// A stackalloc of a constant size that runs at most once in a call is a part of the method's frame.
public sealed class FixedStackBlockTests
{
    private static readonly StructuredBlockExit Return = new StructuredTerminalExit(I(90, CilOperation.Return));

    [Theory]
    [InlineData(CilOperation.ConvertNativeUInt)]
    [InlineData(CilOperation.ConvertNativeInt)]
    public void AConstantSizeIsFoundThroughItsConversion(CilOperation conversion)
    {
        var method = BlockMethods.Of(BlockMethods.Block(0,
            [Constant(0, 5000), I(1, conversion), I(2, CilOperation.LocalAllocate), Constant(3, 7), I(4, CilOperation.LocalAllocate)], Return));

        Assert.Equal([(2, 5000), (4, 7)], Found(method));
    }

    private static readonly ImmutableArray<CilInstruction>[] OtherSizes =
    [
        [I(2, CilOperation.LocalAllocate)],
        [I(1, CilOperation.ConvertNativeUInt), I(2, CilOperation.LocalAllocate)],
        [I(0, CilOperation.LoadLocal, new CilOperand.Index(0)), I(1, CilOperation.ConvertNativeUInt), I(2, CilOperation.LocalAllocate)],
        [Constant(0, 0), I(2, CilOperation.LocalAllocate)],
        [Constant(0, -1), I(2, CilOperation.LocalAllocate)],
        [I(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(8)), I(2, CilOperation.LocalAllocate)],
        [Constant(0, 8), Constant(1, 2), I(1, CilOperation.Multiply), I(2, CilOperation.LocalAllocate)],
        [I(0, CilOperation.LoadLocal, new CilOperand.Index(0)), SizeOfPair(1), I(2, CilOperation.MultiplyCheckedUnsigned), I(3, CilOperation.LocalAllocate)],
        [Constant(0, int.MaxValue / 12 + 1), SizeOfPair(1), I(2, CilOperation.MultiplyCheckedUnsigned), I(3, CilOperation.LocalAllocate)],
        [SizeOfPair(1), I(2, CilOperation.MultiplyCheckedUnsigned), I(3, CilOperation.LocalAllocate)],
    ];

    // `stackalloc Pair[3]`, where a Pair has 12 bytes.
    [Fact]
    public void ARowOfStructsTakesTheirCountTimesTheirSize()
    {
        var method = BlockMethods.Of(BlockMethods.Block(0,
        [
            Constant(0, 3), I(1, CilOperation.ConvertNativeUInt), SizeOfPair(2), I(3, CilOperation.MultiplyCheckedUnsigned), I(4, CilOperation.LocalAllocate),
            SizeOfPair(5), I(6, CilOperation.LocalAllocate),
        ], Return));

        Assert.Equal([(4, 36), (6, 12)], Found(method));
    }

    [Fact]
    public void AnyOtherSizeIsKnownWhenItRuns() =>
        Assert.All(OtherSizes, static instructions => Assert.Empty(Found(BlockMethods.Of(BlockMethods.Block(0, instructions, Return)))));

    // 0 enters the loop of 1 and 2, which leaves to 3.
    [Fact]
    public void EachRunInALoopIsANewBlock()
    {
        var method = BlockMethods.Of(
            Allocating(0, 8, new StructuredFallthroughExit(new(1))),
            Allocating(1, 16, new StructuredConditionalExit(new(18, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(2), new(3))),
            Allocating(2, 32, new StructuredBranchExit(28, new(1))),
            Allocating(3, 64, Return));

        Assert.Equal([(1, 8), (31, 64)], Found(method));
    }

    [Fact]
    public void BlocksThatOnlySomePathsTakeCostTheOthersLittle()
    {
        var method = BlockMethods.Of(
            Allocating(0, 5000, new StructuredConditionalExit(new(8, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(1), new(2))),
            Allocating(1, FixedStackBlockFinder.MaximumConditionalBytes - 4, new StructuredBranchExit(18, new(2))),
            Allocating(2, 8, new StructuredFallthroughExit(new(3))),
            Allocating(3, 4, Return));

        Assert.Equal([(1, 5000), (11, FixedStackBlockFinder.MaximumConditionalBytes - 4), (31, 4)], Found(method));
    }

    // A catch may go back to before its try; a finally only goes on.
    // More than memory holds has to fail where it is allocated, not while the frame's size is added up.
    [Fact]
    public void BlocksPastTheFramesLimitAreAllocatedWhereTheyRun()
    {
        Assert.Empty(Found(BlockMethods.Of(Allocating(0, int.MaxValue - 100, Return))));
        Assert.Equal([(1, FixedStackBlockFinder.MaximumBytes)], Found(BlockMethods.Of(
            Allocating(0, FixedStackBlockFinder.MaximumBytes, new StructuredFallthroughExit(new(1))),
            Allocating(1, 16, Return))));
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    [InlineData(CilExceptionRegionKind.Filter, false)]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    public void AMethodThatCatchesKeepsItsBlocksApart(CilExceptionRegionKind kind, bool found)
    {
        var method = BlockMethods.Of(Allocating(0, 8, Return)) with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty.Add(new(0),
                new StructuredExceptionGroup(new(0), null, 0, 2, [],
                    [new StructuredExceptionClause(kind, 4, 2, null, null, StructuredSequence.Empty, null) { HandlerBlock = new(0) }], [], null, null)),
        };

        Assert.Equal(found ? [(1, 8)] : [], Found(method));
    }

    [Fact]
    public void TheBlocksFollowTheRestOfTheFrame()
    {
        var method = BlockMethods.Of(BlockMethods.Block(0,
        [
            Constant(0, 5), I(1, CilOperation.LocalAllocate), Constant(2, 40), I(3, CilOperation.LocalAllocate), I(4, CilOperation.LocalAllocate),
        ], Return));
        var inner = new RecordingPlanner(new(20, [], [], [], []) { DirectValueLoadOffsets = [4] });
        var planner = new FixedStackBlockPlanner(inner, Finder());

        var layout = planner.Create(method);

        Assert.Equal(96, layout.Size);
        Assert.Equal(4, Assert.Single(layout.DirectValueLoadOffsets));
        Assert.Equal([(1, new FixedStackBlock(32, 5)), (3, new(48, 40))],
            layout.FixedStackBlocks.OrderBy(static block => block.Key).Select(static block => (block.Key, block.Value)));
        // The inner planner sees no stackalloc but the last one.
        Assert.Equal([CilOperation.LoadInt32, CilOperation.ConvertNativeUInt, CilOperation.LoadInt32, CilOperation.ConvertNativeUInt, CilOperation.LocalAllocate],
            inner.Planned!.Header.Instructions.Select(static instruction => instruction.Operation));
        Assert.Same(method.Blocks, inner.Planned.Blocks);
    }

    [Fact]
    public void AFrameWithoutSuchBlocksIsTheInnerPlanners()
    {
        var method = BlockMethods.Of(BlockMethods.Block(0, [I(0, CilOperation.LocalAllocate)], Return));
        var inner = new RecordingPlanner(new(20, [], [], [], []));

        Assert.Same(inner.Layout, new FixedStackBlockPlanner(inner, Finder()).Create(method));
        Assert.Same(method, inner.Planned);
    }

    [Fact]
    public void ThePartsAreNeeded()
    {
        var inner = new RecordingPlanner(new(0, [], [], [], []));

        var types = CreateTypeOperands(new FakeProgram());

        Assert.Throws<ArgumentNullException>("values", () => new FixedStackBlockFinder(null!, types));
        Assert.Throws<ArgumentNullException>("types", () => new FixedStackBlockFinder(new Pairs(), null!));
        Assert.Throws<ArgumentNullException>("inner", () => new FixedStackBlockPlanner(null!, Finder()));
        Assert.Throws<ArgumentNullException>("blocks", () => new FixedStackBlockPlanner(inner, null!));
        Assert.Throws<ArgumentNullException>("method", () => new FixedStackBlockPlanner(inner, Finder()).Create(null!));
        Assert.Throws<ArgumentNullException>("method", () => Finder().Find(null!));
    }

    private static (int Instruction, int Size)[] Found(StructuredMethod method) =>
        [.. Finder().Find(method).Select(static block => (block.Key, block.Value))];

    private static FixedStackBlockFinder Finder() => new(new Pairs(), CreateTypeOperands(new FakeProgram()));

    private static CilInstruction SizeOfPair(int offset) => I(offset, CilOperation.SizeOf, new CilOperand.TypeIdentity(Pairs.Type));

    private sealed class Pairs : IValueLayoutProvider
    {
        public static readonly CliTypeIdentity Type = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);

        public ValueLayout GetValueLayout(CliTypeIdentity type) => new(type, 12, 4, []);
    }

    private static CilInstruction Constant(int offset, int value) => I(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    // Block N's stackalloc is the instruction at N * 10 + 1.
    private static StructuredBlockDefinition Allocating(int id, int size, StructuredBlockExit exit) =>
        BlockMethods.Block(id, [Constant(id * 10, size), I((id * 10) + 1, CilOperation.LocalAllocate)], exit);

    private sealed class RecordingPlanner(ValueFrameLayout layout) : IValueFrameLayoutPlanner
    {
        public ValueFrameLayout Layout => layout;

        public StructuredMethod? Planned { get; private set; }

        public ValueFrameLayout Create(StructuredMethod method, NativeImportLookups? nativeImports = null,
            MemberExecutionReads? memberExecution = null, ManagedByRefMethodEffects? byRefEffects = null,
            AddressTakenScalarPromotionPlan? addressTakenScalarPromotions = null,
            AddressTakenAggregatePromotionPlan? addressTakenAggregatePromotions = null,
            ScalarCallLifetimePlan? scalarCallLifetimes = null, ReturnBufferLocal? returnBufferLocal = null,
            StructConventionStorage? structConventions = null)
        {
            Planned = method;
            return layout;
        }
    }
}
