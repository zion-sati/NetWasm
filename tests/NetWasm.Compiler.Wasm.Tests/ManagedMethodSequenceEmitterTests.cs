// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ManagedMethodSequenceEmitterTests
{
    [Fact]
    public void TerminalFramePlacementDelegatesConditionAndClearsPlacementBeforeRecursing()
    {
        var program = new FakeProgram();
        var method = WithEntryStack(CreateMethod(program,
            new StructuredConditionalExit(new(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null),
                new StructuredBlockId(1), new StructuredBlockId(1)),
            I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1))), CliValueKind.I4);
        var placement = new TerminalBranchValueFramePlacement(
            new(Block(0), StructuredSequence.Empty, StructuredSequence.Empty, true, []), new(0, [], [], [], []));
        var context = CreateMethodEmissionContext() with { TerminalBranchValueFramePlacement = placement };
        var frames = new RecordingTerminalFrames();
        var blocks = new RecordingControlFlowEmitter();

        var result = AsEmitter(CreateEmitter(blocks, frames: frames)).Emit(new RecordingInstructionWriter(),
            method, method.Body, context, CreateInstructionModuleTarget(program), CreateFunctionIndexResolver(program));

        Assert.Equal(1, frames.Calls);
        Assert.Same(placement, frames.Placement);
        Assert.Equal(1, result.OriginalBlockEmissionCounts[0]);
        Assert.Equal(1, blocks.Calls);
        Assert.Null(Assert.Single(blocks.Contexts).TerminalBranchValueFramePlacement);
        Assert.Same(placement, context.TerminalBranchValueFramePlacement);
    }

    private sealed class RecordingTerminalFrames : ITerminalBranchValueFrameEmitter
    {
        public int Calls { get; private set; }
        public TerminalBranchValueFramePlacement? Placement { get; private set; }
        public void Emit(IWasmInstructionWriter code, StructuredMethodHeader header, MethodEmissionContext context,
            TerminalBranchValueFramePlacement placement,
            Func<StructuredBlockOccurrence, MethodEmissionContext, ConditionValue> emitCondition,
            Action<StructuredSequence, MethodEmissionContext> emitBody)
        {
            Calls++;
            Placement = placement;
            Assert.Null(context.TerminalBranchValueFramePlacement);
            _ = emitCondition(placement.Plan.Condition, context);
            emitBody(placement.Plan.WhenTrue, context);
        }
    }

    [Fact]
    public void ExceptionReplicasExecuteAndEachFunctionStartsWithFreshOwnership()
    {
        var program = new FakeProgram();
        var method = CreateMethod(program);
        var group = new StructuredExceptionGroupId(7);
        var blocks = new RecordingControlFlowEmitter { Blocks = [(Block(0), false, true)] };
        var exceptions = new RecordingExceptionRegionEmitter { EmitSequence = true, Replica = true };
        var instructions = new RecordingInstructionDispatcher();
        var emitter = AsEmitter(CreateEmitter(blocks, exceptions: exceptions, dispatcher: instructions));
        var input = CreateMethodEmissionContext() with
        {
            EmittedExceptionGroups = [group],
            RecordOriginalBlockOwnership = false,
        };
        for (var function = 0; function < 2; function++)
        {
            blocks.ExceptionGroup = group;
            var result = emitter.Emit(new RecordingInstructionWriter(), method, StructuredSequence.Empty,
                input, CreateInstructionModuleTarget(program), CreateFunctionIndexResolver(program));
            Assert.Equal(1, result.OriginalBlockEmissionCounts[0]);
        }
        Assert.Equal(8, instructions.Operations.Count);
        Assert.Equal([true, false, true, false], blocks.Contexts.Select(context => context.RecordOriginalBlockOwnership));
        Assert.NotSame(input.EmittedExceptionGroups, blocks.Contexts[0].EmittedExceptionGroups);
        Assert.NotSame(blocks.Contexts[0].EmittedExceptionGroups, blocks.Contexts[2].EmittedExceptionGroups);
        Assert.Equal([group], input.EmittedExceptionGroups);
    }

    [Theory]
    [InlineData(null, 100)]
    [InlineData(71, 102)]
    public void StackTraceLocationsUseOriginalOffsetsAfterInstructionExpansion(int? originalOffset, int expectedSymbol)
    {
        var program = new FakeProgram();
        var instruction = I(0, CilOperation.Nop) with { OriginalOffset = originalOffset };
        var method = CreateMethod(program,
            new StructuredTerminalExit(I(1, CilOperation.Return)), instruction, I(1, CilOperation.Return));
        var blocks = new RecordingControlFlowEmitter { Blocks = [(Block(0), false, true)] };
        var locations = new RecordingStackTraceFrameLocationEmitter();
        var target = CreateInstructionModuleTarget(program) with
        {
            StackTraceLookups = StackTraceMethodLookups.Of(StackTraceMethodPlan.Disabled with
            {
                LocationSymbols = ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty
                    .Add(9, [new(0, 100), new(20, 101), new(70, 102)]),
            }),
        };

        AsEmitter(CreateEmitter(blocks, locations: locations)).Emit(
            new RecordingInstructionWriter(), method, StructuredSequence.Empty,
            CreateMethodEmissionContext() with { StackTraceMethod = new(default, null, new(ProgramNumberKind.TracedMethod, 9)) }, target,
            CreateFunctionIndexResolver(program));

        Assert.Equal((9, expectedSymbol), locations.Updates[0]);
        Assert.Equal((9, 100), locations.Updates[1]);
        Assert.Equal(2, locations.Updates.Count);
    }

    [Fact]
    public void SyntheticLeaveRoutingCopiesDoNotRepeatProtectedBlockBodies()
    {
        var program = new FakeProgram();
        var method = CreateMethod(
            program,
            new StructuredLeaveExit(2, new StructuredBlockId(1)),
            I(0, CilOperation.Nop),
            I(2, CilOperation.Leave));
        method = AddBlock(
            method,
            1,
            new StructuredTerminalExit(I(3, CilOperation.Return)),
            I(3, CilOperation.Return));
        var blocks = new RecordingControlFlowEmitter
        {
            Blocks =
            [
                (Block(0, I(0, CilOperation.Nop), I(2, CilOperation.Leave)), false, false),
                (Block(0, I(0, CilOperation.Nop), I(2, CilOperation.Leave)), true, true),
                (Block(1, I(3, CilOperation.Return)), true, true),
                (Block(1, I(3, CilOperation.Return)), false, false),
                (Block(1, I(3, CilOperation.Return)), true, true),
            ],
        };
        var leaves = new RecordingLeaveEmitter();
        var dispatcher = new RecordingInstructionDispatcher();
        var emitter = AsEmitter(CreateEmitter(
            blocks,
            leaves: leaves,
            dispatcher: dispatcher));

        var result = emitter.Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal(1, result.OriginalBlockEmissionCounts[0]);
        Assert.Equal(2, result.OriginalBlockEmissionCounts[1]);
        Assert.Equal(4, dispatcher.Operations.Count);
        Assert.Equal(1, leaves.Calls);
        Assert.DoesNotContain(CilOperation.Branch, dispatcher.Operations);
    }

    [Fact]
    public void StructuredBranchExitIsConsumedByStructuredRouting()
    {
        var program = new FakeProgram();
        var method = CreateMethod(
            program,
            new StructuredBranchExit(1, new StructuredBlockId(1)),
            I(0, CilOperation.Nop),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(2)));
        var blocks = new RecordingControlFlowEmitter
        {
            Blocks = [(Block(0), false, true)],
        };
        var dispatcher = new RecordingInstructionDispatcher();

        AsEmitter(CreateEmitter(blocks, dispatcher: dispatcher)).Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal([CilOperation.Nop], dispatcher.Operations);
    }

    [Fact]
    public void EmitsPlainConditionalTerminatorAndReturnsItsConditionValue()
    {
        var program = new FakeProgram();
        var method = WithEntryStack(
            CreateMethod(
                program,
                new StructuredConditionalExit(
                    new StructuredCondition(
                        0,
                        CilOperation.BranchIfTrue,
                        0,
                        CliValueKind.I4,
                        null),
                    new StructuredBlockId(1),
                    new StructuredBlockId(1)),
                I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1))),
            CliValueKind.I4);
        var blocks = new RecordingControlFlowEmitter
        {
            Blocks =
            [
                (Block(0, I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1))), true, true),
            ],
        };
        var emitter = AsEmitter(CreateEmitter(blocks));

        var result = emitter.Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal(new ConditionValue(0, CliValueKind.I4), blocks.Conditions.Single());
        Assert.Equal(1, result.OriginalBlockEmissionCounts[0]);
    }

    [Fact]
    public void EmitsComparisonTerminatorThroughComparisonCapability()
    {
        var program = new FakeProgram();
        var method = WithEntryStack(
            CreateMethod(
                program,
                new StructuredConditionalExit(
                    new StructuredCondition(
                        0,
                        CilOperation.BranchIfEqual,
                        0,
                        CliValueKind.I4,
                        CliValueKind.I4),
                    new StructuredBlockId(1),
                    new StructuredBlockId(1)),
                I(0, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(1))),
            CliValueKind.I4,
            CliValueKind.I4);
        var blocks = new RecordingControlFlowEmitter
        {
            Blocks =
            [
                (Block(0, I(0, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(1))), true, true),
            ],
        };
        var comparisons = new RecordingBranchComparisonEmitter();
        var emitter = AsEmitter(CreateEmitter(
            blocks,
            branchComparisons: comparisons));

        emitter.Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal([CilOperation.BranchIfEqual], comparisons.Operations);
        Assert.Equal(new ConditionValue(0, CliValueKind.I4), blocks.Conditions.Single());
    }

    [Fact]
    public void RejectsConditionalTerminatorOutsideStructuredCondition()
    {
        var program = new FakeProgram();
        var method = WithEntryStack(
            CreateMethod(
                program,
                new StructuredConditionalExit(
                    new StructuredCondition(
                        0,
                        CilOperation.BranchIfTrue,
                        0,
                        CliValueKind.I4,
                        null),
                    new StructuredBlockId(1),
                    new StructuredBlockId(1)),
                I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1))),
            CliValueKind.I4);
        var blocks = new RecordingControlFlowEmitter
        {
            Blocks =
            [
                (Block(0, I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1))), false, true),
            ],
        };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            AsEmitter(CreateEmitter(blocks)).Emit(
                new RecordingInstructionWriter(),
                method,
                StructuredSequence.Empty,
                CreateMethodEmissionContext(),
                CreateInstructionModuleTarget(program),
                CreateFunctionIndexResolver(program)));

        Assert.Contains("outside a structured condition", exception.Message);
    }

    [Fact]
    public void EmitsExceptionRegionAndRecursivelyEmitsItsSequence()
    {
        var program = new FakeProgram();
        var method = CreateMethod(program);
        var group = new StructuredExceptionGroupId(0);
        var blocks = new RecordingControlFlowEmitter
        {
            ExceptionGroup = group,
        };
        var exceptions = new RecordingExceptionRegionEmitter
        {
            EmitSequence = true,
        };
        var emitter = AsEmitter(CreateEmitter(blocks, exceptions: exceptions));

        emitter.Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program),
            loopBreakDepth: 2,
            loopContinueDepth: 3,
            exceptionLeaveDepth: 4);

        Assert.Equal(1, exceptions.Calls);
        Assert.Equal(2, blocks.Calls);
        Assert.Equal(4, blocks.InitialExceptionLeaveDepth);
        Assert.Equal(4, exceptions.EnclosingLeaveDepths[0]);
        Assert.Equal((1, 2, 3), exceptions.SequenceDepths.Single());
    }

    [Fact]
    public void FallthroughExitCompletesWithoutEmittingAControlTransfer()
    {
        var program = new FakeProgram();
        var method = CreateMethod(program);
        var block = Assert.Single(method.Blocks.Values);
        method = method with
        {
            Header = method.Header with { Instructions = [] },
            Blocks = method.Blocks.SetItem(
                block.Id,
                block with
                {
                    Instructions = [],
                    Exit = new StructuredFallthroughExit(null),
                }),
        };
        var occurrence = new StructuredBlockOccurrence(
            method.EntryBlock,
            StructuredBlockRole.Owner);
        var controlFlow = new RecordingControlFlowEmitter
        {
            Blocks = [(occurrence, false, true)],
        };
        var result = CreateEmitter(controlFlow).Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal(1, result.OriginalBlockEmissionCounts[method.EntryBlock.Value]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeaveExitRequiresItsSourceInstruction(bool hasUnrelatedInstruction)
    {
        var program = new FakeProgram();
        var method = CreateMethod(program);
        var block = Assert.Single(method.Blocks.Values);
        var targetBlockId = new StructuredBlockId(method.EntryBlock.Value + 1);
        var targetBlock = block with
        {
            Id = targetBlockId,
            StartOffset = block.StartOffset + 1,
        };
        var instructions = hasUnrelatedInstruction
            ? method.Header.Instructions
            : [];
        method = method with
        {
            Header = method.Header with { Instructions = instructions },
            Blocks = method.Blocks.SetItem(
                block.Id,
                block with
                {
                    Instructions = instructions,
                    Exit = new StructuredLeaveExit(10, targetBlockId),
                })
                .Add(targetBlockId, targetBlock),
        };
        var occurrence = new StructuredBlockOccurrence(
            method.EntryBlock,
            StructuredBlockRole.Owner);
        var controlFlow = new RecordingControlFlowEmitter
        {
            Blocks = [(occurrence, false, true)],
        };
        var leaves = new RecordingLeaveEmitter();
        var emitter = CreateEmitter(
            controlFlow,
            leaves: leaves);

        var exception = Record.Exception(() => emitter.Emit(
            new RecordingInstructionWriter(),
            method,
            StructuredSequence.Empty,
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program)));
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(0, leaves.Calls);
    }

    private static ManagedMethodSequenceEmitter CreateEmitter(
        RecordingControlFlowEmitter controlFlow,
        RecordingExceptionRegionEmitter? exceptions = null,
        RecordingLeaveEmitter? leaves = null,
        RecordingBranchComparisonEmitter? branchComparisons = null,
        RecordingInstructionDispatcher? dispatcher = null,
        RecordingStackTraceFrameLocationEmitter? locations = null,
        ITerminalBranchValueFrameEmitter? frames = null)
    {
        var layouts = new RecordingLayoutProvider();
        return new ManagedMethodSequenceEmitter(
            layouts,
            exceptions ?? new RecordingExceptionRegionEmitter(),
            controlFlow,
            leaves ?? new RecordingLeaveEmitter(),
            branchComparisons ?? new RecordingBranchComparisonEmitter(),
            dispatcher ?? new RecordingInstructionDispatcher(),
            locations ?? new RecordingStackTraceFrameLocationEmitter(),
            new ManagedAggregateValueInstructionEmitter(
                layouts,
                new ValueFrameAddressEmitter(layouts)),
            new ManagedAggregateValueReloadEmitter(
                layouts,
                new ValueFrameAddressEmitter(layouts)),
            frames ?? CreateTerminalBranchValueFrames(new FakeProgram(), layouts, WasmRuntimeImports.CreateCatalog()),
            new ScalarCallPreservationEmitter(layouts, new ValueFrameAddressEmitter(layouts)),
            new NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification.ProofVerificationRequestFactory(
                new NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification.RuledOutExceptionReader()),
            new BlockFrameAddressEmitter(new ValueFrameAddressEmitter(layouts)));
    }

    private static IManagedMethodSequenceEmitter AsEmitter(
        IManagedMethodSequenceEmitter emitter) => emitter;

    private static StructuredMethod CreateMethod(FakeProgram program) =>
        CreateMethod(
            program,
            new StructuredTerminalExit(I(1, CilOperation.Return)),
            I(0, CilOperation.Nop),
            I(1, CilOperation.Return));

    private static StructuredMethod CreateMethod(
        FakeProgram program,
        StructuredBlockExit exit,
        params CilInstruction[] instructions)
    {
        var allInstructions = instructions.ToImmutableArray();
        var exitOffset = ExitOffset(exit);
        var blockInstructions = exitOffset is int offset
            ? allInstructions.RemoveAll(instruction => instruction.Offset == offset)
            : allInstructions;
        var definition = new StructuredBlockDefinition(
            new StructuredBlockId(0),
            allInstructions[0].Offset,
            blockInstructions,
            [],
            exit)
        {
            EndOffset = allInstructions[^1].NextOffset,
        };
        return new StructuredMethod(
            new StructuredMethodHeader(
                program.GetMethod(ConstructorKey),
                null,
                3,
                [],
                [],
                allInstructions),
            new StructuredBlockId(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(
                new StructuredBlockId(0),
                definition),
            StructuredSequence.Empty,
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }

    private static StructuredMethod AddBlock(
        StructuredMethod method,
        int index,
        StructuredBlockExit exit,
        params CilInstruction[] instructions)
    {
        var allInstructions = instructions.ToImmutableArray();
        var exitOffset = ExitOffset(exit);
        var blockInstructions = exitOffset is int offset
            ? allInstructions.RemoveAll(instruction => instruction.Offset == offset)
            : allInstructions;
        var id = new StructuredBlockId(index);
        var definition = new StructuredBlockDefinition(
            id,
            allInstructions[0].Offset,
            blockInstructions,
            [],
            exit)
        {
            EndOffset = allInstructions[^1].NextOffset,
        };
        return method with
        {
            Header = method.Header with
            {
                Instructions = [.. method.Header.Instructions, .. allInstructions],
            },
            Blocks = method.Blocks.Add(id, definition),
        };
    }

    private static StructuredMethod WithEntryStack(
        StructuredMethod method,
        params CliValueKind[] stack) => method with
        {
            Blocks = method.Blocks.SetItem(
                new StructuredBlockId(0),
                method.Blocks[new StructuredBlockId(0)] with
                {
                    EntryStack = [.. stack],
                }),
        };

    private static int? ExitOffset(StructuredBlockExit exit) => exit switch
    {
        StructuredBranchExit branch => branch.InstructionOffset,
        StructuredLeaveExit leave => leave.InstructionOffset,
        StructuredConditionalExit conditional => conditional.Condition.InstructionOffset,
        StructuredTerminalExit terminal => terminal.Instruction.Offset,
        _ => null,
    };

    private static StructuredBlockOccurrence Block(
        int index,
        params CilInstruction[] instructions) =>
        new(new StructuredBlockId(index), StructuredBlockRole.Owner);

    private sealed class RecordingControlFlowEmitter : IStructuredControlFlowEmitter
    {
        public List<(
            StructuredBlockOccurrence Block,
            bool IncludeConditional,
            bool RecordOriginal)> Blocks
        { get; init; } = [];
        public StructuredExceptionGroupId? ExceptionGroup { get; set; }
        public int Calls { get; private set; }
        public int? InitialExceptionLeaveDepth { get; private set; }
        public List<ConditionValue> Conditions { get; } = [];
        public List<MethodEmissionContext> Contexts { get; } = [];

        public void Emit(
            IWasmInstructionWriter code,
            StructuredMethod method,
            StructuredSequence sequence,
            MethodEmissionContext context,
            Func<StructuredBlockOccurrence, bool, bool, MethodEmissionContext, ConditionValue> emitBlock,
            Func<StructuredExceptionRegion, MethodEmissionContext, int?, int?, int?, int?, IEnumerable<ExceptionRegionWork>>
                emitExceptionRegion,
            int? loopBreakDepth = null,
            int? loopContinueDepth = null,
            int? exceptionLeaveDepth = null,
            int? dispatcherContinueDepth = null)
        {
            Calls++;
            InitialExceptionLeaveDepth ??= exceptionLeaveDepth;
            Contexts.Add(context);
            foreach (var item in Blocks)
            {
                Conditions.Add(emitBlock(item.Block, item.IncludeConditional, item.RecordOriginal, context));
            }
            if (ExceptionGroup is { } group)
            {
                ExceptionGroup = null;
                // Each body the group yields is a sequence of its own, as the real emitter's step stack runs it.
                foreach (var work in emitExceptionRegion(
                    new StructuredExceptionRegion(group, null),
                    context,
                    loopBreakDepth,
                    loopContinueDepth,
                    dispatcherContinueDepth,
                    exceptionLeaveDepth))
                {
                    Emit(code, method, work.Body!, work.Context, emitBlock, emitExceptionRegion,
                        work.LoopBreakDepth, work.LoopContinueDepth, work.ExceptionLeaveDepth);
                }
            }
        }
    }

    private sealed class RecordingExceptionRegionEmitter : IExceptionRegionEmitter
    {
        public bool EmitSequence { get; init; }
        public bool Replica { get; init; }
        public int Calls { get; private set; }
        public List<(int? BreakDepth, int? ContinueDepth, int? LeaveDepth)> SequenceDepths { get; } = [];
        public List<int?> EnclosingLeaveDepths { get; } = [];

        public IEnumerable<ExceptionRegionWork> Emit(
            IWasmInstructionWriter code,
            StructuredMethod method,
            StructuredExceptionRegion region,
            MethodEmissionContext context,
            IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
            int? loopBreakDepth = null,
            int? loopContinueDepth = null,
            int? dispatcherContinueDepth = null,
            int? enclosingLeaveDepth = null)
        {
            Calls++;
            EnclosingLeaveDepths.Add(enclosingLeaveDepth);
            if (!EmitSequence)
            {
                yield break;
            }
            yield return ExceptionRegionWork.Sequence(
                StructuredSequence.Empty,
                Replica ? context with { RecordOriginalBlockOwnership = false } : context,
                1,
                2,
                3);
            SequenceDepths.Add((1, 2, 3));
        }
    }

    private sealed class RecordingLeaveEmitter : IStructuredLeaveEmitter
    {
        public int Calls { get; private set; }

        public void Emit(
            IWasmInstructionWriter code,
            CilInstruction instruction,
            StructuredContinuationId? continuation,
            MethodEmissionContext context) => Calls++;
    }

    private sealed class RecordingBranchComparisonEmitter : IBranchComparisonEmitter
    {
        public List<CilOperation> Operations { get; } = [];

        public void Compare(
            IWasmInstructionWriter code,
            CilOperation operation,
            CliValueKind leftType,
            CliValueKind rightType) => Operations.Add(operation);
    }

    private sealed class RecordingInstructionDispatcher : ICilInstructionDispatcher
    {
        public List<CilOperation> Operations { get; } = [];

        public void Emit(
            InstructionEmissionRequest request,
            IWasmInstructionWriter code,
            IFunctionIndexResolver functionIndices) => Operations.Add(request.Instruction.Operation);
    }

    private sealed class RecordingStackTraceFrameLocationEmitter :
        IStackTraceFrameLocationEmitter
    {
        public List<(int Method, int Symbol)> Updates { get; } = [];

        public void Update(
            IWasmInstructionWriter code,
            ProgramNumber methodId,
            ProgramNumber symbolId,
            RuntimeImportSelection runtimeImportSelection)
            => Updates.Add((methodId.Value, symbolId.Value));
    }
}
