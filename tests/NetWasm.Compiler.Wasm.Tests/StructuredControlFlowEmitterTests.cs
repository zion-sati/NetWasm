// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Emission.Planning;

public sealed class StructuredControlFlowEmitterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChecksCachedArraysBeforeLoopNotOnBackedge(bool postTest)
    {
        var snapshots = new RecordingEntryChecks(true);
        var entrySnapshots = new RecordingEntrySnapshots(snapshots);
        IStructuredControlFlowEmitter emitter = new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), entrySnapshots, snapshots,
            new LazyRootFrameEmitter(new RecordingLayoutProvider(), WasmRuntimeImports.CreateCatalog()), new RecordingLoopRoots());
        var body = new StructuredSequence([new StructuredCode(Block(1))]);
        StructuredRegion loop = postTest
            ? new StructuredPostTestLoop(body, Block(0), true, StructuredSequence.Empty, StructuredSequence.Empty)
            : new StructuredLoop(Block(0), true, body, StructuredSequence.Empty, StructuredSequence.Empty);
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, new StructuredSequence([loop]), CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4), (_, _, _, _, _, _) => { });

        Assert.Equal([new StructuredBlockId(0)], entrySnapshots.Entries);
        Assert.Equal([new StructuredBlockId(0)], snapshots.Entries);
        Assert.Equal(WasmOpcodes.I32Constant, code.ToArray()[0]);
        Assert.Single(code.ToInstructions(), value => value.Opcode == WasmOpcodes.Loop);
    }

    // Each loop shape the lazy frame plan names enters the frame before it begins, ahead of its cached array checks; a loop
    // the plan does not name, and a method without a plan, enter nothing.
    [Theory]
    [InlineData("loop")]
    [InlineData("rotated")]
    [InlineData("post-test")]
    [InlineData("labeled")]
    public void EntersTheFrameBeforeALoopThePlanNames(string shape)
    {
        var frames = new RecordingLazyRootFrames();
        var loopRoots = new RecordingLoopRoots();
        IStructuredControlFlowEmitter emitter = new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), new RecordingEntryChecks(true), frames, loopRoots);
        var body = new StructuredSequence([new StructuredCode(Block(1))]);
        StructuredRegion Loop() => shape switch
        {
            "loop" => new StructuredLoop(Block(0), true, body, StructuredSequence.Empty, StructuredSequence.Empty),
            "rotated" => new StructuredLoop(Block(0), true, body, StructuredSequence.Empty, StructuredSequence.Empty),
            "post-test" => new StructuredPostTestLoop(body, Block(0), true, StructuredSequence.Empty, StructuredSequence.Empty),
            _ => new StructuredLabeledLoop(new StructuredBlockId(0), body),
        };
        var named = Loop();
        var other = Loop();
        var context = CreateContext() with
        {
            LoopRotation = shape == "rotated" ? LoopRotationPolicy.Guarded : LoopRotationPolicy.Disabled,
            LazyRootFrame = new LazyRootFramePlan([], [])
            {
                EntryLoops = ImmutableHashSet.Create<StructuredRegion>(ReferenceEqualityComparer.Instance, named),
            },
        };
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, new StructuredSequence([named, other]), context,
            (_, _, _) => new ConditionValue(0, CliValueKind.I4), (_, _, _, _, _, _) => { });

        Assert.Equal([LazyRootFrameStep.Ensure], frames.Steps);
        Assert.Equal(WasmOpcodes.Unreachable, code.ToArray()[0]);
        // The loop's root slots are asked for once its frame is entered, and for a loop that enters none.
        Assert.Equal([named, other], loopRoots.Asked.Select(static asked => asked.Loop));
        Assert.Equal(1, loopRoots.Asked[0].Written);
        Assert.Equal(2, code.ToInstructions().Count(value => value.Opcode == WasmOpcodes.Loop));

        frames.Steps.Clear();
        emitter.Emit(new RecordingInstructionWriter(), new StructuredSequence([named]), context with { LazyRootFrame = null },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4), (_, _, _, _, _, _) => { });
        Assert.Empty(frames.Steps);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var emitter = CreateEmitter();
        var code = new RecordingInstructionWriter();
        var sequence = StructuredSequence.Empty;
        var context = CreateContext();
        Func<StructuredBlockOccurrence, bool, bool, ConditionValue> emitBlock =
            (_, _, _) => new ConditionValue(0, CliValueKind.I4);
        Action<StructuredExceptionRegion, MethodEmissionContext, int?, int?, int?, int?>
            emitExceptionRegion = (_, _, _, _, _, _) => { };

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            null!, sequence, context, emitBlock, emitExceptionRegion));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            code, null!, context, emitBlock, emitExceptionRegion));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            code, sequence, null!, emitBlock, emitExceptionRegion));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            code, sequence, context, null!, emitExceptionRegion));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            code, sequence, context, emitBlock, null!));
        Assert.Throws<ArgumentNullException>(() => new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), new RecordingEntryChecks(), null!, new RecordingLoopRoots()));
        Assert.Equal("loopRoots", Assert.Throws<ArgumentNullException>(() => new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), new RecordingEntryChecks(), new RecordingLazyRootFrames(), null!)).ParamName);
        Assert.Equal("dispatchers", Assert.Throws<ArgumentNullException>(() => new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            null!, new RecordingEntrySnapshots(), new RecordingEntryChecks(), new RecordingLazyRootFrames(), new RecordingLoopRoots())).ParamName);
        Assert.Equal("arrayEntryChecks", Assert.Throws<ArgumentNullException>(() => new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), null!, new RecordingLazyRootFrames(), new RecordingLoopRoots())).ParamName);
        Assert.Equal("arrayEntrySnapshots", Assert.Throws<ArgumentNullException>(() => new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), null!, new RecordingEntryChecks(), new RecordingLazyRootFrames(), new RecordingLoopRoots())).ParamName);
    }

    // An exception group's emission yields its bodies and the groups nested in it; work that is neither fails.
    [Fact]
    public void AnExceptionGroupThatYieldsNeitherABodyNorAGroupFails()
    {
        var program = new FakeProgram();
        var method = EmitterTestSupport.Structure(
            program,
            program.GetMethod(EmitterTestSupport.EntryKey),
            EmitterTestSupport.I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            EmitterTestSupport.I(1, CilOperation.Return));
        var region = new StructuredExceptionRegion(new(0), null);

        var thrown = Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(
            new EmitterTestSupport.RecordingInstructionWriter(),
            method,
            new StructuredSequence([region]),
            CreateContext(),
            (_, _, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => [default(ExceptionRegionWork)]));

        Assert.Equal("An exception group yielded neither a body nor a nested group.", thrown.Message);
    }

    [Theory]
    [InlineData(CliValueKind.ManagedReference, false, 2)]
    [InlineData(CliValueKind.ManagedReference, true, 2)]
    [InlineData(CliValueKind.ManagedAddress, false, 2)]
    [InlineData(CliValueKind.I8, false, 2)]
    [InlineData(CliValueKind.NativeInt, true, 2)]
    [InlineData(CliValueKind.NativeInt, false, 0)]
    [InlineData(CliValueKind.I4, false, 0)]
    public void ConditionalNormalizesEverySupportedConditionWidth(
        CliValueKind kind,
        bool memory64,
        int expectedEqualZeroCount)
    {
        var condition = Block(0);
        var emitted = new List<(bool IsCondition, bool IsOriginal)>();
        var code = new RecordingInstructionWriter();
        var target = memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32;
        IStructuredControlFlowEmitter emitter =
            new[] { new StructuredControlFlowEmitter(
                new StructuredConditionValueEmitter(new RecordingLayoutProvider(target)),
                new ControlFlowDispatcherEmitter(
                    DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), new RecordingEntryChecks(),
                new LazyRootFrameEmitter(new RecordingLayoutProvider(target), WasmRuntimeImports.CreateCatalog()), new RecordingLoopRoots()) }
                .Cast<IStructuredControlFlowEmitter>()
                .Single();

        emitter.Emit(
            code,
            new StructuredSequence([
                new StructuredIf(
                    condition,
                    new StructuredSequence([new StructuredCode(Block(
                        1,
                        StructuredBlockRole.ExecutingReplica))]),
                    new StructuredSequence([new StructuredCode(Block(2))])),
            ]),
            CreateContext(),
            (block, isCondition, isOriginal) =>
            {
                emitted.Add((isCondition, isOriginal));
                return new ConditionValue(0, kind);
            },
            (_, _, _, _, _, _) => { },
            loopBreakDepth: 1,
            loopContinueDepth: 2,
            exceptionLeaveDepth: 3);

        var bytes = code.ToArray();
        Assert.Equal(3, emitted.Count);
        Assert.Equal((true, true), emitted[0]);
        Assert.Equal((false, false), emitted[1]);
        Assert.Equal((false, true), emitted[2]);
        Assert.Equal(expectedEqualZeroCount, bytes.Count(value =>
            value is WasmOpcodes.I32EqualZero or WasmOpcodes.I64EqualZero));
        Assert.Contains(WasmOpcodes.Else, bytes);
    }

    [Fact]
    public void EmptyFalseConditionalOmitsElse()
    {
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            new StructuredSequence([
                new StructuredIf(Block(0), StructuredSequence.Empty, StructuredSequence.Empty),
            ]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        Assert.DoesNotContain(WasmOpcodes.Else, code.ToArray());
    }

    [Fact]
    public void ConditionalPropagatesAbsentSurroundingDepthsToBothArms()
    {
        var emitted = new List<int>();

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([
                new StructuredIf(
                    Block(0),
                    new StructuredSequence([new StructuredCode(Block(1))]),
                    new StructuredSequence([new StructuredCode(Block(2))])),
            ]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        Assert.Equal([0, 1, 2], emitted);
    }

    [Fact]
    public void ExceptionRegionEmbeddedInParentKeepsItsFallthrough()
    {
        var parent = Group();
        var child = Group();
        var sequence = new StructuredSequence(
                [new StructuredExceptionRegion(
                    child.Id,
                    new StructuredContinuationId(0))]);
        var context = CreateContext() with { ActiveExceptionGroup = parent };
        var code = new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer()));
        int? fallthrough = null;

        CreateEmitter().Emit(
            code,
            sequence,
            context,
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (exception, _, _, _, _, _) =>
            {
                fallthrough = exception.FallthroughContinuation?.Value;
            });

        Assert.Equal(0, fallthrough);
    }

    [Fact]
    public void ExceptionRegionReceivesSurroundingLoopDepths()
    {
        var group = Group();
        var sequence = new StructuredSequence(
            [new StructuredExceptionRegion(
                group.Id,
                new StructuredContinuationId(0))]);
        int? capturedBreakDepth = null;
        int? capturedContinueDepth = null;

        CreateEmitter().Emit(
            new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer())),
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, loopBreakDepth, loopContinueDepth, _, _) =>
            {
                capturedBreakDepth = loopBreakDepth;
                capturedContinueDepth = loopContinueDepth;
            },
            loopBreakDepth: 2,
            loopContinueDepth: 3);

        Assert.Equal(2, capturedBreakDepth);
        Assert.Equal(3, capturedContinueDepth);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(6)]
    public void ExceptionRegionReceivesTheSurroundingLeaveDepth(int? leaveDepth)
    {
        var group = Group();
        var sequence = new StructuredSequence(
            [new StructuredExceptionRegion(
                group.Id,
                new StructuredContinuationId(0))]);
        var captured = false;
        int? capturedLeaveDepth = -1;

        CreateEmitter().Emit(
            new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer())),
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, enclosingLeaveDepth) =>
            {
                captured = true;
                capturedLeaveDepth = enclosingLeaveDepth;
            },
            exceptionLeaveDepth: leaveDepth);

        Assert.True(captured);
        Assert.Equal(leaveDepth, capturedLeaveDepth);
    }

    [Theory]
    [InlineData(true, CilOperation.EndFinally, 4, 5u)]
    [InlineData(true, CilOperation.Throw, 4, null)]
    [InlineData(false, CilOperation.EndFinally, 4, null)]
    public void AnEndFinallyBranchesToItsHandlersEndWhereOtherCodeMayFollow(
        bool followed, CilOperation terminal, int? handlerEnd, uint? expected)
    {
        var ending = Block(1);
        var sequence = new StructuredSequence([
            new StructuredIf(
                Block(0),
                new StructuredSequence([new StructuredCode(ending)]),
                StructuredSequence.Empty),
        ]);
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            EndingWith(StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence), ending, terminal),
            sequence,
            CreateContext() with { BranchesToHandlerEnd = followed },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: handlerEnd);

        Assert.Equal(
            expected is { } depth ? [WasmInstructionOperand.Unsigned(depth)] : [],
            code.ToInstructions()
                .Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand));
    }

    // Falling out of a loop's body loops back, and out of a labeled block's body reaches the block it is named for.
    [Theory]
    [InlineData("alone", false, null)]
    [InlineData("alone", true, 4u)]
    [InlineData("arm", false, null)]
    [InlineData("arm", true, 5u)]
    [InlineData("other arm", false, null)]
    [InlineData("other arm", true, 5u)]
    [InlineData("loop", false, 8u)]
    [InlineData("loop's step", false, 7u)]
    [InlineData("loop's exit", false, null)]
    [InlineData("loop's exit", true, 5u)]
    [InlineData("rotated loop", false, 8u)]
    [InlineData("rotated loop's exit", false, null)]
    [InlineData("post-test loop", false, 8u)]
    [InlineData("post-test loop's step", false, 8u)]
    [InlineData("post-test loop's exit", false, null)]
    [InlineData("labeled block", false, 5u)]
    [InlineData("labeled loop", false, null)]
    [InlineData("labeled loop", true, 5u)]
    public void AnEndFinallyFallsOutOnlyOfItsHandlersEnd(string place, bool followed, uint? expected)
    {
        var ending = Block(1);
        var end = new StructuredSequence([new StructuredCode(ending)]);
        var none = StructuredSequence.Empty;
        StructuredRegion region = place switch
        {
            "arm" => new StructuredIf(Block(0), end, none),
            "other arm" => new StructuredIf(Block(0), none, end),
            "loop" or "rotated loop" => new StructuredLoop(Block(0), true, end, none, none),
            "loop's step" => new StructuredLoop(Block(0), true, none, end, none),
            "loop's exit" or "rotated loop's exit" => new StructuredLoop(Block(0), true, none, none, end),
            "post-test loop" => new StructuredPostTestLoop(end, Block(0), true, none, none),
            "post-test loop's step" => new StructuredPostTestLoop(none, Block(0), true, end, none),
            "post-test loop's exit" => new StructuredPostTestLoop(none, Block(0), true, none, end),
            "labeled block" => new StructuredLabeledBlock(new(2), end),
            "labeled loop" => new StructuredLabeledLoop(ending.Block, end),
            _ => new StructuredCode(ending),
        };
        var sequence = new StructuredSequence(followed ? [region, new StructuredCode(Block(2))] : [region]);
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            EndingWith(StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence), ending, CilOperation.EndFinally),
            sequence,
            CreateContext() with { LoopRotation = place.StartsWith("rotated", StringComparison.Ordinal) ? LoopRotationPolicy.Guarded : LoopRotationPolicy.Disabled },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 4);

        // The other branches are the loops' own, which stay in their blocks.
        Assert.Equal(
            expected is { } depth ? [WasmInstructionOperand.Unsigned(depth)] : [],
            code.ToInstructions()
                .Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand)
                .Except([WasmInstructionOperand.Unsigned(0), WasmInstructionOperand.Unsigned(1)]));
    }

    [Fact]
    public void AnEndFinallyThatDoesNotEndItsHandlerNeedsToKnowWhereItEnds()
    {
        var ending = Block(1);
        var sequence = new StructuredSequence([new StructuredCode(ending), new StructuredCode(Block(2))]);

        Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            EndingWith(StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence), ending, CilOperation.EndFinally),
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { }));
    }

    // A handler's body ends the handler; a nested protected block's continuation, which its handler's code may follow,
    // doesn't.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void AnEndFinallyInAGroupsBodyFallsOutWhereNoCodeFollowsTheBody(bool followed, int branches)
    {
        var ending = Block(1);
        var body = new StructuredSequence([new StructuredCode(ending)]);
        var sequence = new StructuredSequence([new StructuredExceptionRegion(Group().Id, new StructuredContinuationId(0))]);
        var context = CreateContext() with { BranchesToHandlerEnd = followed };
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            EndingWith(StructuredControlFlowEmitterTestExtensions.CreateMethod(body), ending, CilOperation.EndFinally),
            sequence,
            CreateContext(),
            (_, _, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => [ExceptionRegionWork.Sequence(body, context, null, null, 3)]);

        Assert.Equal(branches, code.ToInstructions().Count(instruction =>
            instruction.Opcode == WasmOpcodes.Branch && instruction.Operand == WasmInstructionOperand.Unsigned(3)));
    }

    // A continuation's body stands so many Wasm blocks inside the code around its region and may branch to the labels there.
    [Theory]
    [InlineData(7, 2u)]
    [InlineData(8, 3u)]
    public void AContinuationBranchesToTheLabelsAroundItsRegion(int label, uint depth)
    {
        var branch = new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(label))]);
        var code = new RecordingInstructionWriter();

        EmitGroupInLabels(code, ExceptionRegionWork.Continuation(branch, CreateContext(), 2, null, null, null));

        Assert.Equal(WasmInstructionOperand.Unsigned(depth),
            Assert.Single(code.ToInstructions(), instruction => instruction.Opcode == WasmOpcodes.Branch).Operand);
    }

    [Fact]
    public void AProtectedBodySeesNoLabelAroundItsRegion()
    {
        var branch = new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(7))]);

        Assert.ThrowsAny<Exception>(() => EmitGroupInLabels(
            new RecordingInstructionWriter(), ExceptionRegionWork.Sequence(branch, CreateContext(), null, null, null)));
    }

    // A group inside a protected body stands inside the region's own blocks, and so do its continuations.
    [Fact]
    public void AContinuationInAProtectedBodySeesNoLabelAroundTheRegion()
    {
        var branch = new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(7))]);

        Assert.ThrowsAny<Exception>(() => EmitGroupInLabels(
            new RecordingInstructionWriter(),
            ExceptionRegionWork.Nested(new StructuredExceptionRegion(Group().Id, null), CreateContext(), 0),
            ExceptionRegionWork.Continuation(branch, CreateContext(), 2, null, null, null)));
    }

    // Emits a region in two labeled blocks; each region met yields the next work.
    private static void EmitGroupInLabels(RecordingInstructionWriter code, params ExceptionRegionWork[] works)
    {
        var next = 0;
        var region = new StructuredSequence([new StructuredExceptionRegion(Group().Id, null)]);
        var inner = new StructuredSequence([new StructuredLabeledBlock(new StructuredBlockId(7), region)]);
        var sequence = new StructuredSequence([new StructuredLabeledBlock(new StructuredBlockId(8), inner)]);

        CreateEmitter().Emit(code, StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence), sequence, CreateContext(),
            (_, _, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => [works[next++]]);
    }

    [Fact]
    public void ADispatchersEndFinallyBranchesToItsHandlersEnd()
    {
        var own = Block(3);
        var exit = Block(5);
        var dispatcher = new StructuredDispatcher(
            own.Block,
            [new StructuredDispatcherBlock(own, null, null)],
            [new StructuredDispatcherExit(exit.Block, new StructuredSequence([new StructuredCode(exit)]))]);
        var sequence = new StructuredSequence([dispatcher]);
        var method = StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence);
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            EndingWith(EndingWith(method, own, CilOperation.EndFinally), exit, CilOperation.EndFinally),
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 4);

        // Inside the dispatcher's block, loop and if, whether the block is its own or an exit's.
        Assert.Equal(2, code.ToInstructions().Count(instruction =>
            instruction.Opcode == WasmOpcodes.Branch &&
            instruction.Operand == WasmInstructionOperand.Unsigned(7)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void AFinallyHandlersRegionsHaveNoLeaveTest(bool inFinally, int expected)
    {
        var group = Group();
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            new StructuredSequence([new StructuredCode(Block(0))]),
            CreateContext() with
            {
                ActiveExceptionGroup = group,
                ExceptionContinuationLocals = ImmutableDictionary<StructuredExceptionGroupId, int>.Empty.Add(group.Id, 9),
                InFinallyHandler = inFinally,
            },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 0);

        Assert.Equal(expected, code.ToInstructions().Count(instruction =>
            instruction.Opcode == WasmOpcodes.BranchIf));
    }

    private static StructuredMethod EndingWith(
        StructuredMethod method, StructuredBlockOccurrence block, CilOperation terminal) =>
        method with
        {
            Blocks = method.Blocks.SetItem(block.Block, method.Blocks[block.Block] with
            {
                Exit = new StructuredTerminalExit(EmitterTestSupport.I(block.Block.Value, terminal)),
            }),
        };

    [Fact]
    public void ConditionalAndLoopBreakDepthAreOwnedByStructuredEmitter()
    {
        var block = Block(0);
        var conditional = new StructuredIf(
            block,
            new StructuredSequence([new StructuredLoopBreak()]),
            StructuredSequence.Empty);
        var sequence = new StructuredSequence([conditional]);
        var outputBuffer = new WasmBinaryBuffer();
        var output = new WasmBinaryWriter(outputBuffer);
        var code = new WasmInstructionWriter(output);

        CreateEmitter().Emit(
            code,
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            0);

        var bytes = new WasmBinarySnapshotReader(outputBuffer).Read();
        Assert.Contains(WasmOpcodes.If, bytes);
        Assert.Contains(WasmOpcodes.Branch, bytes);
        Assert.DoesNotContain(WasmOpcodes.I32EqualZero, bytes);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void PreTestLoopPreservesConditionSenseContinueAndExitSelection(
        bool continueWhenTrue,
        int expectedEqualZeroCount)
    {
        var condition = Block(0);
        var loop = new StructuredLoop(
            condition,
            continueWhenTrue,
            new StructuredSequence([new StructuredLoopContinue()]),
            StructuredSequence.Empty,
            StructuredSequence.Empty);
        var outputBuffer = new WasmBinaryBuffer();
        var output = new WasmBinaryWriter(outputBuffer);
        var code = new WasmInstructionWriter(output);

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        var bytes = new WasmBinarySnapshotReader(outputBuffer).Read();
        Assert.Equal(expectedEqualZeroCount, bytes.Count(value =>
            value == WasmOpcodes.I32EqualZero));
        Assert.Equal(1, CountSequence(bytes, WasmOpcodes.BranchIf, 1));
        Assert.Equal(2, CountSequence(bytes, WasmOpcodes.Branch, 0));
        Assert.Equal(0, CountSequence(bytes, WasmOpcodes.Branch, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RotatedLoopGuardsEntryAndRepeatsItsConditionAtTheBottom(bool continueWhenTrue)
    {
        var emitted = new List<(int Block, bool Owner)>();
        var code = new RecordingInstructionWriter();
        var loop = new StructuredLoop(
            Block(0),
            continueWhenTrue,
            new StructuredSequence([new StructuredCode(Block(1))]),
            new StructuredSequence([new StructuredCode(Block(2))]),
            new StructuredSequence([new StructuredCode(Block(3))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext() with { LoopRotation = LoopRotationPolicy.Guarded },
            (block, _, owner) =>
            {
                emitted.Add((block.Block.Value, owner));
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        // The guard leaves when the condition fails; the bottom repeats while it holds.
        Assert.Equal([(0, true), (1, true), (2, true), (0, false), (3, true)], emitted);
        var opcodes = code.ToInstructions().Where(instruction => instruction.Opcode is not WasmOpcodes.LocalGet)
            .Select(instruction => instruction.Opcode).ToArray();
        WasmInstruction[] guard = continueWhenTrue
            ? [WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero)]
            : [];
        WasmInstruction[] bottom = continueWhenTrue
            ? []
            : [WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero)];
        Assert.Equal(1, opcodes.Count(opcode => opcode == WasmOpcodes.I32EqualZero));
        Assert.Equal(2, code.ToInstructions().Count(instruction =>
            instruction == WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(0))));
        Assert.Equal(
            [WasmOpcodes.Block, WasmOpcodes.Block, .. guard.Select(instruction => instruction.Opcode), WasmOpcodes.BranchIf,
                WasmOpcodes.Loop, WasmOpcodes.Block, WasmOpcodes.End, WasmOpcodes.Block, WasmOpcodes.End,
                .. bottom.Select(instruction => instruction.Opcode), WasmOpcodes.BranchIf, WasmOpcodes.End, WasmOpcodes.End,
                WasmOpcodes.End],
            opcodes);
    }

    // A continue of a rotated loop tests the loop's condition itself and branches straight back to the loop, or past
    // it to the exit body, so no block joins the continues with the body's end: a continue in an if's arm and one in a
    // labeled block each carry their own copy of the bottom test, at their own depth. The continue that ends the body
    // branches to the test, which follows it anyway.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RotatedLoopContinueTestsTheConditionItself(bool continueWhenTrue)
    {
        var emitted = new List<(int Block, bool Owner)>();
        var code = new RecordingInstructionWriter();
        var loop = new StructuredLoop(
            Block(0),
            continueWhenTrue,
            new StructuredSequence([
                new StructuredIf(Block(1), new StructuredSequence([new StructuredLoopContinue()]), StructuredSequence.Empty),
                new StructuredLabeledBlock(new StructuredBlockId(3),
                    new StructuredSequence([new StructuredCode(Block(2)), new StructuredLoopContinue()])),
                new StructuredCode(Block(3)),
                new StructuredLoopContinue(),
            ]),
            StructuredSequence.Empty,
            new StructuredSequence([new StructuredCode(Block(4))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext() with { LoopRotation = LoopRotationPolicy.Guarded },
            (block, _, owner) =>
            {
                emitted.Add((block.Block.Value, owner));
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        // The guard, then each continue's copy of the condition, then the bottom's.
        Assert.Equal([(0, true), (1, true), (0, false), (2, true), (0, false), (3, true), (0, false), (4, true)], emitted);
        var opcodes = code.ToInstructions().Where(instruction => instruction.Opcode is not WasmOpcodes.LocalGet).ToArray();
        WasmInstruction[] test = continueWhenTrue ? [] : [WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero)];
        WasmInstruction[] Continue(uint depth) =>
        [
            .. test,
            WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(depth + 1)),
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(depth + 2)),
        ];
        // In the if's arm and in the labeled block the continue block is one out; the last continue leaves it.
        Assert.Equal(Continue(1), opcodes.SkipWhile(instruction => instruction.Opcode != WasmOpcodes.If).Skip(1)
            .Take(Continue(1).Length));
        Assert.Equal(
            [
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(3)),
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(3)),
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(0)),
            ],
            opcodes.Where(instruction => instruction.Opcode == WasmOpcodes.Branch));
    }

    // A row of conditions that all lead to a rotated loop's test is laid out in a labeled block named for the test, which
    // ends the body. A branch to that label is a continue: it runs the test itself, except where it ends the body.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BranchToTheLabelBeforeARotatedLoopsTestRunsTheTest(bool continueWhenTrue)
    {
        var (emitted, branches) = EmitRotatedLoop(LoopRotationPolicy.Guarded, continueWhenTrue,
            [RowOfConditions(new StructuredCode(Block(2)), new StructuredIf(Block(3), ToTest(), ToTest()))]);

        Assert.Equal([0, 1, 0, 2, 3, 0], emitted);
        WasmInstruction[] test = continueWhenTrue ? [] : [WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero)];
        // The first arm: back to the loop, four blocks out, or past it. The last if ends the body in both arms, which
        // leave for the bottom test, past the labeled block; the bottom's own branch follows.
        Assert.Equal(
            [
                .. test,
                WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(3)),
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(4)),
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(2)),
                WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(2)),
                .. test,
                WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(0)),
            ],
            branches);
    }

    // The branch stays one to the label where a continue would not run the test (code runs before it, the loop is not
    // rotated, or its test calls and the policy leaves such loops alone), and where the label is not the way to the test:
    // more of the body follows the labeled block, the label names another block, or the branch is in a nested loop.
    [Theory]
    [InlineData("continue-body")]
    [InlineData("not-rotated")]
    [InlineData("test-calls")]
    [InlineData("code-follows")]
    [InlineData("other-label")]
    [InlineData("nested-loop")]
    public void BranchToALabelThatDoesNotLeadToTheTestStaysOne(string shape)
    {
        var last = new StructuredCode(Block(2));
        StructuredRegion row = shape switch
        {
            "other-label" => new StructuredLabeledBlock(new StructuredBlockId(4), new StructuredSequence([
                new StructuredIf(Block(1), new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(4))]),
                    StructuredSequence.Empty), last])),
            "nested-loop" => new StructuredLabeledBlock(new StructuredBlockId(0), new StructuredSequence([
                new StructuredLoop(null, false, new StructuredSequence([
                    new StructuredIf(Block(1), ToTest(), StructuredSequence.Empty), last]),
                    StructuredSequence.Empty, StructuredSequence.Empty)])),
            _ => RowOfConditions(last),
        };

        var (emitted, branches) = EmitRotatedLoop(
            shape switch
            {
                "not-rotated" => LoopRotationPolicy.Disabled,
                "test-calls" => LoopRotationPolicy.CallFree,
                _ => LoopRotationPolicy.Guarded,
            },
            continueWhenTrue: true,
            shape == "code-follows" ? [row, new StructuredCode(Block(3))] : [row],
            shape == "continue-body" ? new StructuredSequence([new StructuredCode(Block(3))]) : StructuredSequence.Empty,
            shape == "test-calls");

        // The guard and the bottom test alone, or one test at the head.
        Assert.Equal(shape is "not-rotated" or "test-calls" ? 1 : 2, emitted.Count(static block => block == 0));
        // From the if's arm to the end of the labeled block, past the nested loop's own blocks.
        Assert.Equal(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(shape == "nested-loop" ? 5u : 1u)),
            branches.First(static instruction => instruction.Opcode == WasmOpcodes.Branch));
    }

    private static StructuredSequence ToTest() => new([new StructuredLabelBranch(new StructuredBlockId(0))]);

    private static StructuredLabeledBlock RowOfConditions(params StructuredRegion[] rest) =>
        new(new StructuredBlockId(0), new StructuredSequence(
            [new StructuredIf(Block(1), ToTest(), StructuredSequence.Empty), .. rest]));

    // The blocks run by a loop whose test is block 0, in order, and its branches with the tests' negations.
    private static (List<int> Emitted, WasmInstruction[] Branches) EmitRotatedLoop(LoopRotationPolicy policy, bool continueWhenTrue,
        ImmutableArray<StructuredRegion> body, StructuredSequence? continueBody = null, bool testCalls = false)
    {
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();
        var loop = new StructuredLoop(Block(0), continueWhenTrue, new StructuredSequence(body),
            continueBody ?? StructuredSequence.Empty, StructuredSequence.Empty);
        var sequence = new StructuredSequence([loop]);
        var method = StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence);
        if (testCalls)
        {
            var test = method.Blocks[loop.Condition!.Block];
            method = method with { Blocks = method.Blocks.SetItem(test.Id, test with { Instructions = [I(0, CilOperation.Call)] }) };
        }
        CreateEmitter().Emit(
            code,
            method,
            sequence,
            CreateContext() with { LoopRotation = policy },
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });
        return (emitted,
            [.. code.ToInstructions().SkipWhile(static instruction => instruction.Opcode != WasmOpcodes.Loop)
                .Where(static instruction => instruction.Opcode is WasmOpcodes.Branch or WasmOpcodes.BranchIf or WasmOpcodes.I32EqualZero)]);
    }

    // A continue keeps branching to the bottom of its loop when something must run before the test (the loop's
    // continue body) and when the loop is not rotated. A nested rotated loop's continue tests the nested loop's
    // condition, and a continue in the nested loop's exit body, which continues the outer loop, tests the outer one's.
    [Theory]
    [InlineData("continue-body")]
    [InlineData("not-rotated")]
    [InlineData("nested")]
    public void ContinueTestsOnlyItsOwnRotatedLoopsCondition(string shape)
    {
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();
        var inner = new StructuredLoop(Block(5), true,
            new StructuredSequence([
                new StructuredIf(Block(6), new StructuredSequence([new StructuredLoopContinue()]), StructuredSequence.Empty),
                new StructuredCode(Block(7)),
            ]),
            StructuredSequence.Empty, new StructuredSequence([new StructuredLoopContinue()]));
        var loop = new StructuredLoop(
            Block(0),
            true,
            new StructuredSequence([shape == "nested" ? inner : new StructuredCode(Block(1)),
                new StructuredIf(Block(2), new StructuredSequence([new StructuredLoopContinue()]), StructuredSequence.Empty),
                new StructuredCode(Block(8))]),
            shape == "continue-body" ? new StructuredSequence([new StructuredCode(Block(3))]) : StructuredSequence.Empty,
            StructuredSequence.Empty);

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext() with
            {
                LoopRotation = shape == "not-rotated" ? LoopRotationPolicy.Disabled : LoopRotationPolicy.Guarded,
            },
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        var branches = code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch).ToArray();
        switch (shape)
        {
            case "continue-body":
                // The continue in the if's arm leaves to the continue body's block, which runs before the one test.
                Assert.Equal([WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1))],
                    branches);
                Assert.Equal([0, 1, 2, 8, 3, 0], emitted);
                break;
            case "not-rotated":
                Assert.Equal(1, emitted.Count(block => block == 0));
                Assert.DoesNotContain(branches, instruction =>
                    instruction == WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(3)));
                break;
            default:
                // The inner loop's continue tests the inner condition (5); the exit body's and the if's test the
                // outer one (0).
                Assert.Equal([0, 5, 6, 5, 7, 5, 0, 2, 0, 8, 0], emitted);
                Assert.Equal(3, branches.Length);
                break;
        }
    }

    // A continue that ends a rotated loop's body, directly or as the last thing in an if arm that ends it (through
    // nested ifs), keeps branching to the bottom test; one followed by more of the body runs the test itself.
    [Theory]
    [InlineData("last", false)]
    [InlineData("arm", false)]
    [InlineData("else-arm", false)]
    [InlineData("nested-arm", false)]
    [InlineData("arm-then-code", true)]
    [InlineData("nested-arm-then-code", true)]
    public void ContinueThatEndsTheBodyBranchesToTheTest(string shape, bool runsTheTest)
    {
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();
        StructuredSequence Continue() => new([new StructuredLoopContinue()]);
        StructuredSequence body = shape switch
        {
            "last" => new([new StructuredCode(Block(1)), new StructuredLoopContinue()]),
            "arm" => new([new StructuredIf(Block(1), Continue(), new([new StructuredCode(Block(2))]))]),
            "else-arm" => new([new StructuredIf(Block(1), new([new StructuredCode(Block(2))]), Continue())]),
            "nested-arm" => new([new StructuredIf(Block(1), new([new StructuredIf(Block(2), Continue(),
                StructuredSequence.Empty)]), StructuredSequence.Empty)]),
            "arm-then-code" => new([new StructuredIf(Block(1), Continue(), StructuredSequence.Empty),
                new StructuredCode(Block(2))]),
            _ => new([new StructuredIf(Block(1), new([new StructuredIf(Block(2), Continue(), StructuredSequence.Empty),
                new StructuredCode(Block(3))]), StructuredSequence.Empty)]),
        };

        CreateEmitter().Emit(
            code,
            new StructuredSequence([new StructuredLoop(Block(0), true, body, StructuredSequence.Empty, StructuredSequence.Empty)]),
            CreateContext() with { LoopRotation = LoopRotationPolicy.Guarded },
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        // The guard and the bottom test, and a third copy when the continue runs it.
        Assert.Equal(runsTheTest ? 3 : 2, emitted.Count(block => block == 0));
        Assert.Equal(runsTheTest ? 1 : 0, code.ToInstructions().Count(instruction => instruction.Opcode == WasmOpcodes.BranchIf &&
            instruction.Operand.UnsignedValue > 1));
    }

    // A loop the lazy frame plan names still enters the frame before it begins when it sits in a rotated loop's body
    // and holds one of that loop's continues, which runs the bottom test from inside it.
    [Fact]
    public void RotatedLoopContinueKeepsANamedInnerLoopsFrameEntry()
    {
        var frames = new RecordingLazyRootFrames();
        IStructuredControlFlowEmitter emitter = new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            new ControlFlowDispatcherEmitter(DispatcherFixtures.Planner()), new RecordingEntrySnapshots(), new RecordingEntryChecks(), frames, new RecordingLoopRoots());
        var named = new StructuredLabeledLoop(new StructuredBlockId(1), new StructuredSequence([
            new StructuredCode(Block(1)),
            new StructuredIf(Block(2), new StructuredSequence([new StructuredLoopContinue()]),
                new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(1))])),
        ]));
        var loop = new StructuredLoop(Block(0), true, new StructuredSequence([named]), StructuredSequence.Empty,
            StructuredSequence.Empty);
        var context = CreateContext() with
        {
            LoopRotation = LoopRotationPolicy.Guarded,
            LazyRootFrame = new LazyRootFramePlan([], [])
            {
                EntryLoops = ImmutableHashSet.Create<StructuredRegion>(ReferenceEqualityComparer.Instance, named),
            },
        };
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, new StructuredSequence([loop]), context,
            (_, _, _) => new ConditionValue(0, CliValueKind.I4), (_, _, _, _, _, _) => { });

        Assert.Equal([LazyRootFrameStep.Ensure], frames.Steps);
        // The continue is two levels inside the continue block (the labeled loop, then the if): back to the rotated
        // loop at 3, past it at 4.
        var instructions = code.ToInstructions();
        Assert.Contains(WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(3)), instructions);
        Assert.Contains(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(4)), instructions);
    }

    [Theory]
    [InlineData(CilOperation.Call, false)]
    [InlineData(CilOperation.CallVirtual, false)]
    [InlineData(CilOperation.CallIndirect, false)]
    [InlineData(CilOperation.NewObject, false)]
    [InlineData(CilOperation.CompareLessThanSigned, true)]
    public void CallFreeRotationLeavesALoopWhoseConditionCalls(CilOperation operation, bool rotated)
    {
        var emitted = new List<int>();
        var loop = new StructuredLoop(
            Block(0),
            true,
            new StructuredSequence([new StructuredCode(Block(1))]),
            StructuredSequence.Empty,
            StructuredSequence.Empty);
        var sequence = new StructuredSequence([loop]);
        var method = StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence);
        var condition = method.Blocks[loop.Condition!.Block];
        method = method with
        {
            Blocks = method.Blocks.SetItem(
                condition.Id,
                condition with { Instructions = [I(0, CilOperation.LoadArgument), I(1, operation)] }),
        };

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            method,
            sequence,
            CreateContext() with { LoopRotation = LoopRotationPolicy.CallFree },
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        // A rotated loop repeats its condition at the bottom; a calling one tests it once.
        Assert.Equal(rotated ? [0, 1, 0] : [0, 1], emitted);
    }

    [Fact]
    public void RotatedLoopKeepsBreakContinueAndSurroundingDepths()
    {
        var code = new RecordingInstructionWriter();
        StructuredSequence Transfers() => new([
            new StructuredLoopBreak(), new StructuredLoopContinue(), new StructuredDispatcherContinue(new StructuredBlockId(7))]);
        var inner = new StructuredLoop(Block(2), true, StructuredSequence.Empty, StructuredSequence.Empty, Transfers());
        var loop = new StructuredLoop(Block(0), true, new StructuredSequence([inner, .. Transfers().Regions]), Transfers(),
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext() with { LoopRotation = LoopRotationPolicy.Guarded },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 2,
            dispatcherContinueDepth: 2);

        // The inner exit body sits one block inside the outer body. In the
        // body and the continuation, break leaves the outer block, continue
        // reaches the condition and the dispatcher lies four blocks out; the
        // outer exit body reaches it through one.
        Assert.Equal(
            [4u, 1u, 7u, 3u, 0u, 6u, 3u, 0u, 6u, 3u],
            code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand.UnsignedValue));
    }

    [Fact]
    public void LabelBranchesCountTheConstructsBetweenThemAndTheirRegions()
    {
        var code = new RecordingInstructionWriter();
        var next = new StructuredBlockId(5);
        var header = new StructuredBlockId(6);
        var inner = new StructuredLoop(
            Block(2),
            true,
            new StructuredSequence([new StructuredLabelBranch(next), new StructuredLabelBranch(header)]),
            StructuredSequence.Empty,
            new StructuredSequence([new StructuredLabelBranch(next)]));
        var sequence = new StructuredSequence([
            new StructuredLabeledBlock(next, new StructuredSequence([
                new StructuredLabeledLoop(header, new StructuredSequence([
                    new StructuredIf(
                        Block(0),
                        new StructuredSequence([new StructuredLabelBranch(next)]),
                        StructuredSequence.Empty),
                    inner,
                    new StructuredLabelBranch(header)]))]))]);

        CreateEmitter().Emit(
            code,
            sequence,
            CreateContext() with { LoopRotation = LoopRotationPolicy.Guarded },
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        // The if adds one level; a rotated loop's body sits four levels in and
        // its exit body one, so the block lies two, five and two out and the
        // loop four and none.
        Assert.Equal(
            [2u, 5u, 4u, 2u, 0u],
            code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand.UnsignedValue));
        Assert.Equal(
            [WasmOpcodes.Block, WasmOpcodes.Loop],
            code.ToInstructions().Where(instruction => instruction.Opcode is WasmOpcodes.Block or WasmOpcodes.Loop)
                .Take(2).Select(instruction => instruction.Opcode));
    }

    // A labeled block inside a loop body adds one level between a break or a
    // continue and the loop it leaves or repeats.
    [Fact]
    public void LabeledRegionsInALoopBodyDeepenItsBreakAndContinue()
    {
        var transfers = new StructuredSequence([new StructuredLoopBreak(), new StructuredLoopContinue()]);
        IEnumerable<uint> Branches(StructuredSequence body)
        {
            var code = new RecordingInstructionWriter();
            CreateEmitter().Emit(
                code,
                new StructuredSequence([new StructuredLoop(Block(2), true, body, StructuredSequence.Empty, StructuredSequence.Empty)]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, _) => { });
            return code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand.UnsignedValue);
        }

        var direct = Branches(transfers).ToArray();
        var labeled = Branches(new([new StructuredLabeledBlock(new StructuredBlockId(5), transfers)])).ToArray();

        // The loop's own branch back to its condition follows the body.
        Assert.Equal(3, direct.Length);
        Assert.Equal([direct[0] + 1, direct[1] + 1, direct[2]], labeled);
    }

    // A labeled block or loop adds one level between a dispatcher continuation or a protected region's leave and its
    // target: an else-if chain's arm inside a dispatcher may break to the dispatcher's next block.
    [Fact]
    public void LabeledRegionsDeepenDispatcherContinuationsAndLeaves()
    {
        (uint[] Branches, int?[] Leaves) Emit(Func<StructuredSequence, StructuredRegion> wrap)
        {
            var code = new RecordingInstructionWriter();
            var leaves = new List<int?>();
            CreateEmitter().Emit(
                code,
                new StructuredSequence([wrap(new([
                    new StructuredDispatcherContinue(new StructuredBlockId(7)),
                    new StructuredExceptionRegion(new StructuredExceptionGroupId(0), null),
                ]))]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, leave) => leaves.Add(leave),
                exceptionLeaveDepth: 3,
                dispatcherContinueDepth: 2);
            return ([.. code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand.UnsignedValue)], [.. leaves]);
        }

        var block = Emit(body => new StructuredLabeledBlock(new StructuredBlockId(5), body));
        var loop = Emit(body => new StructuredLabeledLoop(new StructuredBlockId(5), body));

        Assert.Equal([3u], block.Branches);
        Assert.Equal([4], block.Leaves);
        Assert.Equal([3u], loop.Branches);
        Assert.Equal([4], loop.Leaves);
    }

    [Fact]
    public void LabelBranchOutsideItsRegionIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([new StructuredLabelBranch(new StructuredBlockId(5))]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { }));

    // The cases the table replaces follow it, so that every block is still emitted once.
    [Fact]
    public void ASwitchesBranchTableIsFollowedByTheCasesItReplaces()
    {
        var (first, second) = (new StructuredBlockId(5), new StructuredBlockId(6));
        var table = new StructuredSwitch(Block(1), [Block(2), Block(3)], [first, second], second);
        var sequence = new StructuredSequence([
            new StructuredLabeledBlock(second, new([new StructuredLabeledBlock(first, new([table]))])),
        ]);
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();

        CreateEmitter().Emit(
            code,
            SwitchingAt(new StructuredBlockId(1), first, sequence),
            sequence,
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        Assert.Equal([1, 2, 3], emitted);
        Assert.Single(code.ToInstructions(), static instruction => instruction.Opcode == WasmOpcodes.BranchTable);
    }

    [Fact]
    public void SwitchTargetOutsideItsRegionIsRejected()
    {
        var target = new StructuredBlockId(5);
        var sequence = new StructuredSequence([new StructuredSwitch(Block(1), [], [target], target)]);

        Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            SwitchingAt(new StructuredBlockId(1), target, sequence),
            sequence,
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { }));
    }

    // The sequence's method, with a comparison at the end of the switch's head.
    private static StructuredMethod SwitchingAt(StructuredBlockId head, StructuredBlockId target, StructuredSequence sequence)
    {
        var method = StructuredControlFlowEmitterTestExtensions.CreateMethod(sequence);
        return method with
        {
            Blocks = method.Blocks.SetItem(head, new StructuredBlockDefinition(
                head,
                1,
                [EmitterTestSupport.I(1, CilOperation.BranchIfNotEqual)],
                [],
                new StructuredConditionalExit(
                    new StructuredCondition(1, CilOperation.BranchIfNotEqual, 1, CliValueKind.I4, CliValueKind.I4),
                    target,
                    target))
            {
                EndOffset = 2,
            }),
        };
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void PostTestLoopPreservesConditionSenseAndEmitsEveryBody(
        bool continueWhenTrue,
        int expectedEqualZeroCount)
    {
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();
        var loop = new StructuredPostTestLoop(
            new StructuredSequence([new StructuredCode(Block(1))]),
            Block(2),
            continueWhenTrue,
            new StructuredSequence([new StructuredCode(Block(3))]),
            new StructuredSequence([new StructuredCode(Block(4))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 2);

        Assert.Equal([1, 2, 3, 4], emitted);
        Assert.Equal(expectedEqualZeroCount, code.ToArray().Count(value =>
            value == WasmOpcodes.I32EqualZero));
        Assert.Contains(WasmOpcodes.Loop, code.ToArray());
    }

    [Fact]
    public void PreTestLoopPropagatesPresentLeaveDepthToEveryBody()
    {
        var emitted = new List<int>();
        var loop = new StructuredLoop(
            Block(0),
            true,
            new StructuredSequence([new StructuredCode(Block(1))]),
            new StructuredSequence([new StructuredCode(Block(2))]),
            new StructuredSequence([new StructuredCode(Block(3))]));

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([loop]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 2);

        Assert.Equal([0, 1, 2, 3], emitted);
    }

    [Fact]
    public void PostTestLoopPropagatesAbsentLeaveDepthToEveryBody()
    {
        var emitted = new List<int>();
        var loop = new StructuredPostTestLoop(
            new StructuredSequence([new StructuredCode(Block(1))]),
            Block(2),
            true,
            new StructuredSequence([new StructuredCode(Block(3))]),
            new StructuredSequence([new StructuredCode(Block(4))]));

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([loop]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        Assert.Equal([1, 2, 3, 4], emitted);
    }

    [Fact]
    public void DispatcherEmitsConditionsBodiesExitsAndContinuation()
    {
        var emitted = new List<int>();
        var code = new RecordingInstructionWriter();
        var dispatcher = new StructuredDispatcher(
            new StructuredBlockId(1),
            [
                new StructuredDispatcherBlock(
                    Block(1),
                    new StructuredBlockId(2),
                    new StructuredBlockId(3)),
                new StructuredDispatcherBlock(
                    Block(2),
                    new StructuredBlockId(3),
                    null),
            ],
            [
                new StructuredDispatcherExit(
                    new StructuredBlockId(3),
                    new StructuredSequence([
                        new StructuredCode(Block(4)),
                        new StructuredDispatcherContinue(new StructuredBlockId(1)),
                    ])),
            ]);

        CreateEmitter().Emit(
            code,
            new StructuredSequence([dispatcher]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { },
            loopBreakDepth: 2,
            loopContinueDepth: 3,
            exceptionLeaveDepth: 4);

        Assert.Contains(1, emitted);
        Assert.Contains(2, emitted);
        Assert.Contains(4, emitted);
        Assert.Contains(WasmOpcodes.Loop, code.ToArray());
    }

    [Fact]
    public void DispatcherPropagatesAbsentSurroundingDepthsToExitBody()
    {
        var emitted = new List<int>();
        var dispatcher = new StructuredDispatcher(
            null,
            [],
            [
                new StructuredDispatcherExit(
                    new StructuredBlockId(3),
                    new StructuredSequence([new StructuredCode(Block(4))])),
            ]);

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([dispatcher]),
            CreateContext(),
            (block, _, _) =>
            {
                emitted.Add(block.Block.Value);
                return new ConditionValue(0, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { });

        Assert.Equal([4], emitted);
    }

    [Fact]
    public void DispatcherProvidesItsContinuationDepthToAnExceptionOccurrence()
    {
        var exception = new StructuredExceptionRegion(new(7), null);
        var dispatcher = new StructuredDispatcher(
            null,
            [],
            [
                new StructuredDispatcherExit(
                    new StructuredBlockId(3),
                    new StructuredSequence([exception])),
            ]);
        int? capturedDispatcherDepth = null;

        CreateEmitter().Emit(
            new RecordingInstructionWriter(),
            new StructuredSequence([dispatcher]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (region, _, _, _, dispatcherDepth, _) =>
            {
                Assert.Same(exception, region);
                capturedDispatcherDepth = dispatcherDepth;
            });

        Assert.Equal(1, capturedDispatcherDepth);
    }

    [Fact]
    public void DispatcherExitBodyAdjustsEverySurroundingDepthFromItsActualCase()
    {
        var exception = new StructuredExceptionRegion(new(7), null);
        var dispatcher = new StructuredDispatcher(
            null,
            [],
            [new StructuredDispatcherExit(
                new StructuredBlockId(3),
                new StructuredSequence([
                    new StructuredLoopBreak(),
                    new StructuredLoopContinue(),
                    new StructuredDispatcherContinue(new StructuredBlockId(7)),
                    exception,
                ]))]);
        var code = new RecordingInstructionWriter();
        int? capturedBreakDepth = null;
        int? capturedContinueDepth = null;
        int? capturedDispatcherDepth = null;

        CreateEmitter(new FixedDepthDispatcherEmitter(4)).Emit(
            code,
            new StructuredSequence([dispatcher]),
            CreateContext(Group()),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (region, _, breakDepth, continueDepth, dispatcherDepth, _) =>
            {
                Assert.Same(exception, region);
                capturedBreakDepth = breakDepth;
                capturedContinueDepth = continueDepth;
                capturedDispatcherDepth = dispatcherDepth;
            },
            loopBreakDepth: 2,
            loopContinueDepth: 3,
            exceptionLeaveDepth: 4);

        var instructions = code.ToInstructions();
        Assert.Contains(
            WasmInstruction.WithOperand(
                WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(8)),
            instructions);
        Assert.Contains(
            WasmInstruction.WithOperand(
                WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(9)),
            instructions);
        Assert.Contains(
            WasmInstruction.WithOperand(
                WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(4)),
            instructions);
        Assert.Contains(
            WasmInstruction.WithOperand(
                WasmOpcodes.BranchIf,
                WasmInstructionOperand.Unsigned(10)),
            instructions);
        Assert.Equal(8, capturedBreakDepth);
        Assert.Equal(9, capturedContinueDepth);
        Assert.Equal(4, capturedDispatcherDepth);
    }

    // A dispatcher's exit is emitted with the code around the dispatcher, inside its loop and the two blocks around
    // that: a branch from it to a label around the dispatcher (the code after an enclosing loop it leaves) counts them.
    [Fact]
    public void DispatcherExitBodyReachesTheLabelsAroundTheDispatcher()
    {
        var label = new StructuredBlockId(5);
        var dispatcher = new StructuredDispatcher(
            null,
            [],
            [new StructuredDispatcherExit(
                new StructuredBlockId(3),
                new StructuredSequence([new StructuredLabelBranch(label)]))]);
        var code = new RecordingInstructionWriter();

        CreateEmitter(new FixedDepthDispatcherEmitter(4)).Emit(
            code,
            new StructuredSequence([new StructuredLabeledBlock(label, new StructuredSequence([dispatcher]))]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        // The label ends just outside the dispatcher; the exit sits 4 levels into it, and 2 more.
        Assert.Equal(
            [6u],
            code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch)
                .Select(instruction => instruction.Operand.UnsignedValue));
    }

    [Fact]
    public void DispatcherContinuationOutsideDispatcherFailsDeterministically()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateEmitter().Emit(
                new RecordingInstructionWriter(),
                new StructuredSequence([new StructuredDispatcherContinue(
                    new StructuredBlockId(4))]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, _) => { }));

        Assert.Equal(
            "structured dispatcher continuation was emitted outside a dispatcher",
            exception.Message);
    }

    [Fact]
    public void ConditionalPropagatesDispatcherDepthToBothArms()
    {
        var outputBuffer = new WasmBinaryBuffer();
        var code = new WasmInstructionWriter(new WasmBinaryWriter(outputBuffer));
        var continuation = new StructuredDispatcherContinue(new StructuredBlockId(7));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([
                new StructuredIf(
                    Block(0),
                    new StructuredSequence([continuation]),
                    new StructuredSequence([continuation])),
            ]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            dispatcherContinueDepth: 2);

        Assert.Equal(
            2,
            CountSequence(
                new WasmBinarySnapshotReader(outputBuffer).Read(),
                WasmOpcodes.Branch,
                3));
    }

    [Fact]
    public void PreTestLoopPropagatesDispatcherDepthToEveryBody()
    {
        var outputBuffer = new WasmBinaryBuffer();
        var code = new WasmInstructionWriter(new WasmBinaryWriter(outputBuffer));
        var loop = new StructuredLoop(
            Block(0),
            true,
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]),
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]),
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            dispatcherContinueDepth: 2);

        var bytes = new WasmBinarySnapshotReader(outputBuffer).Read();
        Assert.Equal(1, CountSequence(bytes, WasmOpcodes.Branch, 6));
        Assert.Equal(1, CountSequence(bytes, WasmOpcodes.Branch, 5));
        Assert.Equal(1, CountSequence(bytes, WasmOpcodes.Branch, 3));
    }

    [Fact]
    public void PostTestLoopPropagatesDispatcherDepthToEveryBody()
    {
        var outputBuffer = new WasmBinaryBuffer();
        var code = new WasmInstructionWriter(new WasmBinaryWriter(outputBuffer));
        var loop = new StructuredPostTestLoop(
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]),
            Block(0),
            true,
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]),
            new StructuredSequence([new StructuredDispatcherContinue(new StructuredBlockId(7))]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([loop]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            dispatcherContinueDepth: 2);

        var bytes = new WasmBinarySnapshotReader(outputBuffer).Read();
        Assert.Equal(2, CountSequence(bytes, WasmOpcodes.Branch, 6));
        Assert.Equal(1, CountSequence(bytes, WasmOpcodes.Branch, 3));
    }

    [Fact]
    public void NestedPreTestLoopExitBodyRetainsOuterLoopTargets()
    {
        var code = new RecordingInstructionWriter();
        var inner = new StructuredLoop(
            Block(2),
            true,
            new StructuredSequence([]),
            new StructuredSequence([]),
            new StructuredSequence([new StructuredLoopBreak(), new StructuredLoopContinue()]));
        var outer = new StructuredLoop(
            Block(1),
            true,
            new StructuredSequence([inner]),
            new StructuredSequence([]),
            new StructuredSequence([]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([outer]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        var instructions = code.ToInstructions();
        Assert.Contains(
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(4)),
            instructions);
        Assert.Contains(
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)),
            instructions);
    }

    [Theory]
    [InlineData(false, 3u)]
    [InlineData(true, 1u)]
    public void PostTestContinuationUsesItsOwnLoopTransferDepth(bool continueLoop, uint depth)
    {
        var code = new RecordingInstructionWriter();
        StructuredRegion transfer = continueLoop
            ? new StructuredLoopContinue()
            : new StructuredLoopBreak();
        var loop = new StructuredPostTestLoop(StructuredSequence.Empty, Block(0), true,
            new StructuredSequence([transfer]), StructuredSequence.Empty);
        var emitter = CreateEmitter();

        emitter.Emit(code, new StructuredSequence([loop]), CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { }, loopBreakDepth: 7, loopContinueDepth: 8);

        Assert.Equal(new[] {
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(depth)),
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)),
        }, code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch));
    }

    [Theory]
    [InlineData(false, 1u)]
    [InlineData(true, 2u)]
    public void PostTestBodyContinueRestartsHeaderInsteadOfEvaluatingCondition(
        bool nestedConditional, uint depth)
    {
        var code = new RecordingInstructionWriter();
        var continuation = new StructuredSequence([new StructuredLoopContinue()]);
        var body = nestedConditional
            ? new StructuredSequence([new StructuredIf(Block(1), continuation, StructuredSequence.Empty)])
            : continuation;
        var loop = new StructuredPostTestLoop(body, Block(0), true,
            StructuredSequence.Empty, StructuredSequence.Empty);

        CreateEmitter().Emit(code, new StructuredSequence([loop]), CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        Assert.Equal(new[] {
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(depth)),
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)),
        }, code.ToInstructions().Where(instruction => instruction.Opcode == WasmOpcodes.Branch));
    }

    [Fact]
    public void NestedPostTestLoopExitBodyRetainsOuterLoopTargets()
    {
        var code = new RecordingInstructionWriter();
        var inner = new StructuredPostTestLoop(
            new StructuredSequence([]),
            Block(2),
            true,
            new StructuredSequence([]),
            new StructuredSequence([new StructuredLoopBreak(), new StructuredLoopContinue()]));
        var outer = new StructuredLoop(
            Block(1),
            true,
            new StructuredSequence([inner]),
            new StructuredSequence([]),
            new StructuredSequence([]));

        CreateEmitter().Emit(
            code,
            new StructuredSequence([outer]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { });

        var instructions = code.ToInstructions();
        Assert.Contains(
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(4)),
            instructions);
        Assert.Contains(
            WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)),
            instructions);
    }

    [Fact]
    public void UnknownRegionFailsDeterministically()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateEmitter().Emit(
                new RecordingInstructionWriter(),
                new StructuredSequence([new UnknownRegion()]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, _) => { }));

        Assert.Equal("Unknown structured region UnknownRegion.", exception.Message);
    }

    [Fact]
    public void LoopBreakOutsideLoopFailsDeterministically()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateEmitter().Emit(
                new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer())),
                new StructuredSequence([new StructuredLoopBreak()]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, _) => { }));

        Assert.Equal(
            "structured loop break was emitted outside a loop",
            exception.Message);
    }

    [Fact]
    public void LoopContinueUsesTheStructuredContinueDepth()
    {
        var outputBuffer = new WasmBinaryBuffer();
        var output = new WasmBinaryWriter(outputBuffer);
        var code = new WasmInstructionWriter(output);

        CreateEmitter().Emit(
            code,
            new StructuredSequence([new StructuredLoopContinue()]),
            CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4),
            (_, _, _, _, _, _) => { },
            loopContinueDepth: 2);

        Assert.Equal(
            [WasmOpcodes.Branch, 2],
            new WasmBinarySnapshotReader(outputBuffer).Read());
    }

    [Fact]
    public void LoopContinueOutsideLoopFailsDeterministically()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateEmitter().Emit(
                new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer())),
                new StructuredSequence([new StructuredLoopContinue()]),
                CreateContext(),
                (_, _, _) => new ConditionValue(0, CliValueKind.I4),
                (_, _, _, _, _, _) => { }));

        Assert.Equal(
            "structured loop continue was emitted outside a loop",
            exception.Message);
    }

    [Fact]
    public void LeaveSelectsMatchingExceptionContinuation()
    {
        var group = new StructuredExceptionGroup(
            new StructuredExceptionGroupId(0),
            null,
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuation(
                new StructuredContinuationId(0),
                42,
                new StructuredBlockId(42),
                StructuredSequence.Empty)],
            null,
            null)
        {
            ProtectedBlocks = []
        };
        var context = CreateContext(group);
        var outputBuffer = new WasmBinaryBuffer();
        var output = new WasmBinaryWriter(outputBuffer);
        var code = new WasmInstructionWriter(output);

        IStructuredLeaveEmitter leaves =
            new[] { new StructuredLeaveEmitter() }
                .Cast<IStructuredLeaveEmitter>()
                .Single();
        leaves.Emit(
            code,
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(42)),
            new StructuredContinuationId(0),
            context);

        Assert.Equal(
            [WasmOpcodes.I32Constant, 1, WasmOpcodes.LocalSet, 11],
            new WasmBinarySnapshotReader(outputBuffer).Read());
    }

    [Fact]
    public void LeaveInsideLoopBreaksTowardExceptionCleanup()
    {
        var group = new StructuredExceptionGroup(
            new StructuredExceptionGroupId(0),
            null,
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuation(
                new StructuredContinuationId(0),
                42,
                new StructuredBlockId(42),
                StructuredSequence.Empty)],
            null,
            null)
        {
            ProtectedBlocks = []
        };
        var context = CreateContext(group);
        var leave = I(0, CilOperation.Leave, new CilOperand.BranchTarget(42));
        var block = Block(0);
        var outputBuffer = new WasmBinaryBuffer();
        var output = new WasmBinaryWriter(outputBuffer);
        var code = new WasmInstructionWriter(output);
        IStructuredLeaveEmitter leaves =
            new[] { new StructuredLeaveEmitter() }
                .Cast<IStructuredLeaveEmitter>()
                .Single();

        CreateEmitter().Emit(
            code,
            new StructuredSequence([new StructuredCode(block)]),
            context,
            (_, _, _) =>
            {
                leaves.Emit(code, leave, new StructuredContinuationId(0), context);
                return new ConditionValue(-1, CliValueKind.I4);
            },
            (_, _, _, _, _, _) => { },
            exceptionLeaveDepth: 2);

        Assert.Equal(
            [
                WasmOpcodes.I32Constant,
                1,
                WasmOpcodes.LocalSet,
                11,
                WasmOpcodes.LocalGet,
                11,
                WasmOpcodes.BranchIf,
                2,
            ],
            new WasmBinarySnapshotReader(outputBuffer).Read());
    }

    internal static IStructuredControlFlowEmitter CreateEmitter() =>
        CreateEmitter(new ControlFlowDispatcherEmitter(
            DispatcherFixtures.Planner()));

    private static IStructuredControlFlowEmitter CreateEmitter(
        IControlFlowDispatcherEmitter dispatchers) =>
        new[] { new StructuredControlFlowEmitter(
            new StructuredConditionValueEmitter(new RecordingLayoutProvider()),
            dispatchers, new RecordingEntrySnapshots(), new RecordingEntryChecks(),
            new LazyRootFrameEmitter(new RecordingLayoutProvider(), WasmRuntimeImports.CreateCatalog()), new RecordingLoopRoots()) }
            .Cast<IStructuredControlFlowEmitter>()
            .Single();

    // Records each step, writing an unreachable for it so its place in the code shows.
    private sealed class RecordingLazyRootFrames : ILazyRootFrameEmitter
    {
        public List<LazyRootFrameStep> Steps { get; } = [];

        public void Emit(IWasmInstructionWriter code, LazyRootFrameStep step, MethodEmissionContext context,
            StructuredExceptionGroupId? group = null, IReadOnlySet<int>? publishedSlots = null)
        {
            Steps.Add(step);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        }
    }

    // The loops asked for, each with the number of instructions written before it.
    private sealed class RecordingLoopRoots : ILoopRootPublicationEmitter
    {
        public List<(StructuredRegion Loop, int Written)> Asked { get; } = [];

        public void Emit(IWasmInstructionWriter code, StructuredRegion loop, MethodEmissionContext context) =>
            Asked.Add((loop, (code as RecordingInstructionWriter)?.ToInstructions().Length ?? 0));
    }

    // A loop's entry takes its snapshots before it makes its checks.
    private sealed class RecordingEntrySnapshots(RecordingEntryChecks? checks = null) : IArrayLoopEntrySnapshotEmitter
    {
        public List<StructuredBlockId> Entries { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition)
        {
            if (checks is not null) Assert.Empty(checks.Entries);
            Entries.Add(loopCondition);
        }
    }

    private sealed class RecordingEntryChecks(bool emitMarker = false) : IArrayLoopEntryNullCheckEmitter
    {
        public List<StructuredBlockId> Entries { get; } = [];
        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition)
        {
            Entries.Add(loopCondition);
            if (emitMarker) code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(123)));
        }
    }

    private static StructuredBlockOccurrence Block(
        int index,
        StructuredBlockRole role = StructuredBlockRole.Owner) =>
        new(new StructuredBlockId(index), role);

    internal static MethodEmissionContext CreateContext(
        StructuredExceptionGroup? activeGroup = null)
    {
        var roots = new MethodRootMap(
            EntryKey,
            [],
            []);
        var continuations = activeGroup is null
            ? ImmutableDictionary<StructuredExceptionGroupId, int>.Empty
            : ImmutableDictionary<StructuredExceptionGroupId, int>.Empty.Add(
                activeGroup.Id,
                11);
        return new MethodEmissionContext(
            roots,
            0,
            0,
            WasmLocalLayoutPlanner.CreateEvaluationStack(0, 1),
            6,
            7,
            8,
            ImmutableDictionary<StructuredExceptionGroupId, int>.Empty,
            continuations,
            9,
            new ValueFrameLayout(
                0,
                [],
                [],
                [],
                []),
            10,
            FilterEnvironmentLayout.Empty,
            0,
            12,
            13,
            14,
            15,
            16,
            17,
            ActiveExceptionGroup: activeGroup)
        {
            ManagedThrowFunction = OptionalFunctionIndex.At(7),
        };
    }

    private static StructuredExceptionGroup Group() => new(
        new StructuredExceptionGroupId(0),
        null,
        0,
        1,
        [],
        [],
        [],
        null,
        null)
    {
        ProtectedBlocks = []
    };

    private static int CountSequence(byte[] values, byte first, byte second)
    {
        var count = 0;
        for (var index = 0; index + 1 < values.Length; index++)
        {
            if (values[index] == first && values[index + 1] == second)
            {
                count++;
            }
        }
        return count;
    }

    private sealed record UnknownRegion : StructuredRegion;

    private sealed class FixedDepthDispatcherEmitter(int depth) :
        IControlFlowDispatcherEmitter
    {
        public IEnumerable<DispatcherExitBody> Emit(
            IWasmInstructionWriter code,
            ControlFlowDispatcherEmissionRequest request,
            Action<StructuredDispatcherBlock> emitBlock,
            Action<StructuredDispatcherBlock> emitCondition)
        {
            yield return new(Assert.Single(request.Dispatcher.Exits).Body, depth);
        }
    }
}

internal static class StructuredControlFlowEmitterTestExtensions
{
    internal static void Emit(
        this IStructuredControlFlowEmitter emitter,
        IWasmInstructionWriter code,
        StructuredSequence? sequence,
        MethodEmissionContext context,
        Func<StructuredBlockOccurrence, bool, bool, ConditionValue> emitBlock,
        Action<StructuredExceptionRegion, MethodEmissionContext, int?, int?, int?, int?>
            emitExceptionRegion,
        int? loopBreakDepth = null,
        int? loopContinueDepth = null,
        int? exceptionLeaveDepth = null,
        int? dispatcherContinueDepth = null)
    {
        ArgumentNullException.ThrowIfNull(emitter);
        var method = CreateMethod(sequence ?? StructuredSequence.Empty);
        emitter.Emit(
            code,
            method,
            sequence!,
            context,
            emitBlock,
            emitExceptionRegion,
            loopBreakDepth,
            loopContinueDepth,
            exceptionLeaveDepth,
            dispatcherContinueDepth);
    }

    internal static StructuredMethod CreateMethod(StructuredSequence sequence)
    {
        var occurrences = EnumerateOccurrences(sequence)
            .DistinctBy(occurrence => occurrence.Block)
            .ToArray();
        var blocks = occurrences.ToImmutableDictionary(
            occurrence => occurrence.Block,
            occurrence => new StructuredBlockDefinition(
                occurrence.Block,
                occurrence.Block.Value,
                [EmitterTestSupport.I(
                    occurrence.Block.Value,
                    CilOperation.Nop)],
                [],
                new StructuredFallthroughExit(null))
            {
                EndOffset = occurrence.Block.Value,
            });
        var program = new FakeProgram();
        var entryBlock = occurrences.FirstOrDefault()?.Block ?? new StructuredBlockId(0);
        return new StructuredMethod(
            new StructuredMethodHeader(
                program.GetMethod(EmitterTestSupport.EntryKey),
                null,
                0,
                [],
                [],
                []),
            entryBlock,
            blocks,
            sequence,
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }

    private static IEnumerable<StructuredBlockOccurrence> EnumerateOccurrences(
        StructuredSequence sequence)
    {
        foreach (var region in sequence.Regions)
        {
            switch (region)
            {
                case StructuredCode code:
                    yield return code.Occurrence;
                    break;
                case StructuredIf conditional:
                    yield return conditional.Condition;
                    foreach (var occurrence in EnumerateOccurrences(conditional.WhenTrue))
                    {
                        yield return occurrence;
                    }
                    foreach (var occurrence in EnumerateOccurrences(conditional.WhenFalse))
                    {
                        yield return occurrence;
                    }
                    break;
                case StructuredLoop loop:
                    if (loop.Condition is { } condition)
                    {
                        yield return condition;
                    }
                    foreach (var occurrence in EnumerateOccurrences(loop.Body))
                    {
                        yield return occurrence;
                    }
                    foreach (var occurrence in EnumerateOccurrences(loop.ContinueBody))
                    {
                        yield return occurrence;
                    }
                    foreach (var occurrence in EnumerateOccurrences(loop.ExitBody))
                    {
                        yield return occurrence;
                    }
                    break;
                case StructuredPostTestLoop loop:
                    foreach (var occurrence in EnumerateOccurrences(loop.Body))
                    {
                        yield return occurrence;
                    }
                    yield return loop.Condition;
                    foreach (var occurrence in EnumerateOccurrences(loop.ContinueBody))
                    {
                        yield return occurrence;
                    }
                    foreach (var occurrence in EnumerateOccurrences(loop.ExitBody))
                    {
                        yield return occurrence;
                    }
                    break;
                case StructuredLabeledBlock labeled:
                    foreach (var occurrence in EnumerateOccurrences(labeled.Body))
                    {
                        yield return occurrence;
                    }
                    break;
                case StructuredLabeledLoop labeled:
                    foreach (var occurrence in EnumerateOccurrences(labeled.Body))
                    {
                        yield return occurrence;
                    }
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var block in dispatcher.Blocks)
                    {
                        yield return block.Occurrence;
                    }
                    foreach (var exit in dispatcher.Exits)
                    {
                        foreach (var occurrence in EnumerateOccurrences(exit.Body))
                        {
                            yield return occurrence;
                        }
                    }
                    break;
            }
        }
    }
}
