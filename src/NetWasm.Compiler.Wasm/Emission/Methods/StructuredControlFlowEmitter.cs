// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class StructuredControlFlowEmitter(
    IStructuredConditionValueEmitter conditions,
    IControlFlowDispatcherEmitter dispatchers,
    IArrayLoopEntrySnapshotEmitter arrayEntrySnapshots,
    IArrayLoopEntryNullCheckEmitter arrayEntryChecks,
    ILazyRootFrameEmitter lazyRootFrames,
    ILoopRootPublicationEmitter loopRoots,
    ILogger<WasmModuleEmitterFactory>? diagnosticLogger = null) :
    IStructuredControlFlowEmitter
{
    private static readonly Action<ILogger, int, string, int, int, int, Exception?> LogSequence =
        LoggerMessage.Define<int, string, int, int, int>(
            LogLevel.Trace,
            new EventId(4310, nameof(LogSequence)),
            "Structured sequence emission regions {RegionCount}, first {FirstRegion}, break depth {LoopBreakDepth}, continue depth {LoopContinueDepth}, dispatcher depth {DispatcherContinueDepth}.");

    private static readonly Action<ILogger, string, Exception?> LogInvalidMarker =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(4311, nameof(LogInvalidMarker)),
            "Structured control marker has no active target {MarkerKind}.");

    private readonly ILogger<WasmModuleEmitterFactory> _diagnosticLogger =
        diagnosticLogger ?? NullLogger<WasmModuleEmitterFactory>.Instance;

    private readonly ILazyRootFrameEmitter _lazyRootFrames =
        lazyRootFrames ?? throw new ArgumentNullException(nameof(lazyRootFrames));
    private readonly ILoopRootPublicationEmitter _loopRoots =
        loopRoots ?? throw new ArgumentNullException(nameof(loopRoots));

    private readonly IControlFlowDispatcherEmitter _dispatchers =
        dispatchers ?? throw new ArgumentNullException(nameof(dispatchers));

    private readonly IArrayLoopEntrySnapshotEmitter _arrayEntrySnapshots =
        arrayEntrySnapshots ?? throw new ArgumentNullException(nameof(arrayEntrySnapshots));

    private readonly IArrayLoopEntryNullCheckEmitter _arrayEntryChecks =
        arrayEntryChecks ?? throw new ArgumentNullException(nameof(arrayEntryChecks));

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
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(emitBlock);
        ArgumentNullException.ThrowIfNull(emitExceptionRegion);
        // Labeled branches stay inside labeled regions, conditionals and
        // loops, so every other construct starts without labels.
        new SequenceEmission(this, code, method, emitBlock, emitExceptionRegion).Run(
            sequence,
            new EmissionScope(
                loopBreakDepth,
                loopContinueDepth,
                exceptionLeaveDepth,
                dispatcherContinueDepth,
                Level: 0,
                ImmutableDictionary<StructuredBlockId, int>.Empty,
                context,
                EndsHandler: !context.BranchesToHandlerEnd));
    }

    // Where a sequence's code sits: the relative depths of the enclosing loop's break and continue, the protected
    // region's leave and the dispatcher's continue, and the labels in scope. A label holds the level of its Wasm block,
    // counted from the sequence emission's start, so entering a block costs no work per label: a branch's depth is the
    // current level less the label's. Context is the method's emission state the code runs in: a protected region's
    // bodies run in their group's. RotatedTest is the bottom test of the rotated loop the continue depth names, when
    // that loop's continues run it themselves (RotatedLoopTest). EndsLoopBody marks a sequence that ends that loop's
    // body (the body, or an arm of an if that ends it) and, for a region, the last region of such a sequence. TestFollows
    // is the test's block where a labeled block named for it ends that body: with nothing between the labeled block and
    // the test, a branch to that label is a continue. EndsHandler marks code whose end is its finally or fault handler's:
    // its last region, an arm of an if that ends it, a loop's exit body or a labeled loop's. Falling out of a loop's body
    // loops back, and out of a labeled block's body reaches the block it is named for.
    private readonly record struct EmissionScope(
        int? LoopBreak,
        int? LoopContinue,
        int? ExceptionLeave,
        int? DispatcherContinue,
        int Level,
        ImmutableDictionary<StructuredBlockId, int> Labels,
        MethodEmissionContext Context,
        RotatedLoopTest? RotatedTest = null,
        bool EndsLoopBody = false,
        StructuredBlockId? TestFollows = null,
        bool EndsHandler = false)
    {
        // Inside so many more Wasm blocks, an if or a loop's own blocks: every target is that much farther.
        public EmissionScope Inside(int levels) => new(
            LoopBreak + levels,
            LoopContinue + levels,
            ExceptionLeave + levels,
            DispatcherContinue + levels,
            Level + levels,
            Labels,
            Context,
            RotatedTest,
            TestFollows: TestFollows,
            EndsHandler: EndsHandler);

        // Inside a labeled block or loop, whose own branches go to its label.
        public EmissionScope InsideLabeled(StructuredBlockId label) =>
            Inside(1) with { Labels = Labels.SetItem(label, Level + 1) };

        // Inside a labeled block, which leads to the block it is named for. Conditions that all meet at a rotated loop's
        // test are laid out in one that ends the loop's body, so its end is the body's.
        public EmissionScope InsideLabeledBlock(StructuredBlockId next) =>
            EndsLoopBody && RotatedTest?.Condition.Block == next
                ? InsideLabeled(next) with { EndsLoopBody = true, TestFollows = next }
                : InsideLabeled(next) with { EndsHandler = false };

        // A loop's body or continuation: the loop's own blocks define its break and continue, and the loop its test.
        public EmissionScope InsideLoop(int levels, int loopBreak, int loopContinue) => new(
            loopBreak,
            loopContinue,
            ExceptionLeave + levels,
            DispatcherContinue + levels,
            Level + levels,
            Labels,
            Context);

        // An exit's body inside a dispatcher, whose loop is so many blocks out.
        public EmissionScope InsideDispatcher(int dispatcherLoopDepth) => new(
            LoopBreak + dispatcherLoopDepth + 2,
            LoopContinue + dispatcherLoopDepth + 2,
            ExceptionLeave + dispatcherLoopDepth + 2,
            dispatcherLoopDepth,
            Level + dispatcherLoopDepth + 2,
            Labels,
            Context,
            RotatedTest,
            TestFollows: TestFollows);

        // A body an exception group yields starts as a sequence emission of its own would: no labels and no dispatcher
        // in scope, with the group's targets and context. A continuation's stands after the group's own blocks, so it
        // keeps the labels around the region this scope is of.
        public EmissionScope ExceptionBody(ExceptionRegionWork body) => new(
            body.LoopBreakDepth,
            body.LoopContinueDepth,
            body.ExceptionLeaveDepth,
            null,
            body.ContinuationDepth is int depth ? Level + depth : 0,
            body.ContinuationDepth is null ? ImmutableDictionary<StructuredBlockId, int>.Empty : Labels,
            body.Context,
            EndsHandler: !body.Context.BranchesToHandlerEnd);

        public uint LabelDepth(StructuredBlockId target, string outsideMessage) =>
            Labels.TryGetValue(target, out var level)
                ? (uint)(Level - level)
                : throw new InvalidOperationException(outsideMessage);
    }

    private enum EmissionStepKind
    {
        // A sequence starts: its regions, each followed by its protected region's leave test.
        Sequence,
        Region,
        LeaveTest,
        // A container's code after one of its bodies: an else, the ends of its blocks, its loop's back edge.
        Then,
    }

    private readonly record struct EmissionStep(
        EmissionStepKind Kind,
        EmissionScope Scope,
        StructuredSequence? Sequence = null,
        StructuredRegion? Region = null,
        Action? Then = null);

    // One emission of a sequence, without recursion: structured code nests as deep as a method's dispatchers and
    // labeled blocks (a switch through a table nests a labeled block per target), and the browser compiler runs on the
    // engine's stack. A container writes its opening code, then schedules its bodies and the code after each on a heap
    // stack, last first, so they run in the order the code reads; a body's regions go on top of what follows it.
    // A dispatcher and an exception group yield their bodies (and a group its nested groups), each scheduled on the same
    // stack ahead of the rest of their code.
    private sealed class SequenceEmission(
        StructuredControlFlowEmitter emitter,
        IWasmInstructionWriter code,
        StructuredMethod method,
        Func<StructuredBlockOccurrence, bool, bool, MethodEmissionContext, ConditionValue> emitBlock,
        Func<StructuredExceptionRegion, MethodEmissionContext, int?, int?, int?, int?, IEnumerable<ExceptionRegionWork>>
            emitExceptionRegion)
    {
        private readonly Stack<EmissionStep> _steps = new();

        // Emits the sequence and everything scheduled inside it, leaving what was scheduled before.
        internal void Run(StructuredSequence sequence, EmissionScope scope)
        {
            var floor = _steps.Count;
            Schedule(sequence, scope);
            while (_steps.Count > floor)
            {
                var step = _steps.Pop();
                switch (step.Kind)
                {
                    case EmissionStepKind.Sequence:
                        Begin(step.Sequence!, step.Scope);
                        break;
                    case EmissionStepKind.Region:
                        Emit(step.Region!, step.Scope);
                        break;
                    case EmissionStepKind.LeaveTest:
                        EmitLeaveTest(step.Scope);
                        break;
                    default:
                        step.Then!();
                        break;
                }
            }
        }

        private void Schedule(StructuredSequence sequence, EmissionScope scope) =>
            _steps.Push(new EmissionStep(EmissionStepKind.Sequence, scope, Sequence: sequence));

        // Writes the dispatcher's code up to its next exit body, which goes on the step stack ahead of the rest of the
        // dispatcher's code: a body's own dispatchers nest on the heap, not on the engine's stack.
        private void ContinueDispatcher(IEnumerator<DispatcherExitBody> dispatcher, EmissionScope scope)
        {
            if (!dispatcher.MoveNext())
            {
                dispatcher.Dispose();
                return;
            }

            var exit = dispatcher.Current;
            Then(() => ContinueDispatcher(dispatcher, scope));
            Schedule(exit.Body, scope.InsideDispatcher(exit.LabelDepth));
        }

        // Writes the exception group's code up to its next body or nested group, which goes on the step stack ahead of
        // the rest of the group's code. A nested group starts from the stack too, so trys nest on the heap.
        private void ContinueExceptionGroup(IEnumerator<ExceptionRegionWork> group, EmissionScope scope)
        {
            if (!group.MoveNext())
            {
                group.Dispose();
                return;
            }

            var work = group.Current;
            Then(() => ContinueExceptionGroup(group, scope));
            if (work.Body is { } body)
            {
                Schedule(body, scope.ExceptionBody(work));
                return;
            }

            var nested = work.Group ?? throw new InvalidOperationException(
                "An exception group yielded neither a body nor a nested group.");
            Then(() => ContinueExceptionGroup(
                emitExceptionRegion(nested, work.Context, null, null, null, work.ExceptionLeaveDepth).GetEnumerator(),
                scope.ExceptionBody(work)));
        }

        private void Then(Action then) =>
            _steps.Push(new EmissionStep(EmissionStepKind.Then, default, Then: then));

        private void Begin(StructuredSequence sequence, EmissionScope scope)
        {
            LogSequence(
                emitter._diagnosticLogger,
                sequence.Regions.Length,
                sequence.Regions.IsEmpty
                    ? "empty"
                    : sequence.Regions[0].GetType().Name,
                scope.LoopBreak ?? -1,
                scope.LoopContinue ?? -1,
                scope.DispatcherContinue ?? -1,
                null);
            var last = sequence.Regions.Length - 1;
            for (var index = last; index >= 0; index--)
            {
                _steps.Push(new EmissionStep(EmissionStepKind.LeaveTest, scope));
                _steps.Push(new EmissionStep(
                    EmissionStepKind.Region,
                    scope with
                    {
                        EndsLoopBody = scope.EndsLoopBody && index == last,
                        EndsHandler = scope.EndsHandler && index == last,
                    },
                    Region: sequence.Regions[index]));
            }
        }

        // After each region inside a protected region, a continuation it chose leaves for the region's end.
        private void EmitLeaveTest(EmissionScope scope)
        {
            var context = scope.Context;
            if (scope.ExceptionLeave is int leaveDepth && !context.InFinallyHandler &&
                context.ActiveExceptionGroup is { } activeGroup)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalGet,
                    WasmInstructionOperand.Unsigned((uint)context.ExceptionContinuationLocals[activeGroup.Id])));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.BranchIf,
                    WasmInstructionOperand.Unsigned((uint)leaveDepth)));
            }
        }

        // An endfinally falls out of its handler's end where it stands there, and branches to it from anywhere else.
        private void EmitHandlerEnd(StructuredBlockOccurrence occurrence, EmissionScope scope)
        {
            if (!scope.EndsHandler &&
                method.Blocks[occurrence.Block].Exit is StructuredTerminalExit
                {
                    Instruction.Operation: CilOperation.EndFinally,
                })
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Branch,
                    WasmInstructionOperand.Unsigned((uint)(scope.ExceptionLeave ?? throw new InvalidOperationException(
                        "An endfinally was emitted outside its handler.")))));
            }
        }

        private void Emit(StructuredRegion region, EmissionScope scope)
        {
            var context = scope.Context;
            switch (region)
            {
                case StructuredCode block:
                    emitBlock(
                        block.Occurrence,
                        false,
                        block.Occurrence.Role == StructuredBlockRole.Owner, context);
                    EmitHandlerEnd(block.Occurrence, scope);
                    break;
                case StructuredLoopBreak:
                    if (scope.LoopBreak is null)
                    {
                        LogInvalidMarker(emitter._diagnosticLogger, nameof(StructuredLoopBreak), null);
                    }
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.Branch,
                        WasmInstructionOperand.Unsigned((uint)(scope.LoopBreak ?? throw new InvalidOperationException(
                            "structured loop break was emitted outside a loop")))));
                    break;
                case StructuredLoopContinue:
                    if (scope.LoopContinue is null)
                    {
                        LogInvalidMarker(emitter._diagnosticLogger, nameof(StructuredLoopContinue), null);
                    }
                    EmitContinue(scope, scope.LoopContinue ?? throw new InvalidOperationException(
                        "structured loop continue was emitted outside a loop"));
                    break;
                case StructuredDispatcherContinue dispatcherContinue:
                    if (scope.DispatcherContinue is null)
                    {
                        LogInvalidMarker(
                            emitter._diagnosticLogger,
                            nameof(StructuredDispatcherContinue),
                            null);
                    }
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.I32Constant,
                        WasmInstructionOperand.Signed(dispatcherContinue.Target.Value)));
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.LocalSet,
                        WasmInstructionOperand.Unsigned((uint)context.DispatcherProgramCounter)));
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.Branch,
                        WasmInstructionOperand.Unsigned((uint)(scope.DispatcherContinue ??
                            throw new InvalidOperationException(
                                "structured dispatcher continuation was emitted outside a dispatcher")))));
                    break;
                case StructuredLabeledBlock labeled:
                    BeginLabeled(WasmOpcodes.Block, labeled.Body, scope.InsideLabeledBlock(labeled.Next));
                    break;
                case StructuredLabeledLoop labeled:
                    emitter.EnterBeforeLoop(code, labeled, context);
                    BeginLabeled(WasmOpcodes.Loop, labeled.Body, scope.InsideLabeled(labeled.Header));
                    break;
                case StructuredSwitch table:
                    EmitSwitch(table, scope);
                    break;
                case StructuredLabelBranch branch when scope.TestFollows == branch.Target:
                    EmitContinue(scope, scope.LoopContinue!.Value);
                    break;
                case StructuredLabelBranch branch:
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.Branch,
                        WasmInstructionOperand.Unsigned(scope.LabelDepth(
                            branch.Target,
                            "structured label branch was emitted outside its labeled region"))));
                    break;
                case StructuredExceptionRegion exception:
                    ContinueExceptionGroup(
                        emitExceptionRegion(
                            exception,
                            context,
                            scope.LoopBreak,
                            scope.LoopContinue,
                            scope.DispatcherContinue,
                            scope.ExceptionLeave).GetEnumerator(),
                        scope);
                    break;
                case StructuredDispatcher dispatcher:
                    ContinueDispatcher(emitter._dispatchers.Emit(
                        code,
                        new ControlFlowDispatcherEmissionRequest(
                            method,
                            dispatcher,
                            context.DispatcherProgramCounter,
                            scope.ExceptionLeave),
                        block => emitBlock(
                            block.Occurrence,
                            false,
                            block.Occurrence.Role == StructuredBlockRole.Owner, context),
                        block => emitter.EmitConditionValue(
                            code,
                            context,
                            emitBlock(
                                block.Occurrence,
                                true,
                                block.Occurrence.Role == StructuredBlockRole.Owner, context))).GetEnumerator(), scope);
                    break;
                case StructuredIf conditional:
                    BeginConditional(conditional, scope);
                    break;
                case StructuredLoop { Condition: { } rotatedCondition } loop
                    when Rotates(context.LoopRotation, method, rotatedCondition.Block):
                    emitter.EnterBeforeLoop(code, loop, context);
                    emitter._arrayEntrySnapshots.Emit(code, context, rotatedCondition.Block);
                    emitter._arrayEntryChecks.Emit(code, context, rotatedCondition.Block);
                    BeginRotatedLoop(loop, rotatedCondition, scope);
                    break;
                case StructuredLoop loop:
                    emitter.EnterBeforeLoop(code, loop, context);
                    if (loop.Condition is { } loopCondition)
                    {
                        emitter._arrayEntrySnapshots.Emit(code, context, loopCondition.Block);
                        emitter._arrayEntryChecks.Emit(code, context, loopCondition.Block);
                    }
                    BeginLoop(loop, scope);
                    break;
                case StructuredPostTestLoop loop:
                    emitter.EnterBeforeLoop(code, loop, context);
                    emitter._arrayEntrySnapshots.Emit(code, context, loop.Condition.Block);
                    emitter._arrayEntryChecks.Emit(code, context, loop.Condition.Block);
                    BeginPostTestLoop(loop, scope);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unknown structured region {region.GetType().Name}.");
            }
        }

        // A Wasm block or loop whose label is the named block's. A labeled region's code may leave it any way an if's
        // may: a flat else-if chain's arm that breaks out of a loop inside a dispatcher reaches the dispatcher's next
        // block, and a leave its protected region's continuation.
        private void BeginLabeled(byte opcode, StructuredSequence body, EmissionScope inside)
        {
            Write(opcode);
            Then(() => End());
            Schedule(body, inside);
        }

        private void BeginConditional(StructuredIf conditional, EmissionScope scope)
        {
            var context = scope.Context;
            emitter.EmitConditionValue(
                code,
                context,
                emitBlock(
                    conditional.Condition,
                    true,
                    conditional.Condition.Role == StructuredBlockRole.Owner, context));
            Write(WasmOpcodes.If);
            Then(() => End());
            // An if that ends a rotated loop's body ends it in each arm.
            var arms = scope.Inside(1) with { EndsLoopBody = scope.EndsLoopBody };
            if (!conditional.WhenFalse.Regions.IsEmpty)
            {
                Schedule(conditional.WhenFalse, arms);
                Then(() => code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else)));
            }
            Schedule(conditional.WhenTrue, arms);
        }

        // The head's code ends in its first case's test, whose result goes unused: the value it compared, the stack
        // slot under the test's copy, indexes the table, whose entries are the depths of the targets' labeled blocks.
        // The chain's other blocks are the cases the table replaces: they follow it, where nothing reaches them, so
        // emission still accounts for every original block once, and wasm-opt drops them. Each leaves the operand
        // stack as it was.
        private void EmitSwitch(StructuredSwitch table, EmissionScope scope)
        {
            var context = scope.Context;
            emitBlock(table.Head, true, table.Head.Role == StructuredBlockRole.Owner, context);
            var test = (StructuredConditionalExit)method.Blocks[table.Head.Block].Exit;
            emitter.EmitConditionValue(code, context, new ConditionValue(test.Condition.StackSlot - 1, CliValueKind.I4));
            const string Outside = "A structured switch target was emitted outside its labeled region.";
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.BranchTable,
                WasmInstructionOperand.BranchTable(
                    [.. table.Cases.Select(target => scope.LabelDepth(target, Outside))],
                    scope.LabelDepth(table.Default, Outside))));
            foreach (var block in table.Chain)
            {
                emitBlock(block, true, block.Role == StructuredBlockRole.Owner, context);
            }
        }

        // block, block, loop: the condition leaves for the second block, then the body in a fourth block, which a
        // continue leaves for the continuation; the continuation branches back to the loop, and the exit's code follows
        // the second block. An unconditional loop runs its body until a break, return or exception-region continuation
        // leaves it.
        private void BeginLoop(StructuredLoop loop, EmissionScope scope)
        {
            var context = scope.Context;
            Write(WasmOpcodes.Block);
            Write(WasmOpcodes.Block);
            Write(WasmOpcodes.Loop);
            if (loop.Condition is { } condition)
            {
                emitter.EmitConditionValue(
                    code,
                    context,
                    emitBlock(
                        condition,
                        true,
                        condition.Role == StructuredBlockRole.Owner, context));
                if (loop.ContinueWhenConditionTrue)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
                }
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.BranchIf,
                    WasmInstructionOperand.Unsigned(1)));
            }
            Write(WasmOpcodes.Block);
            Then(() => End());
            Schedule(loop.ExitBody, scope.Inside(1));
            Then(() =>
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Branch,
                    WasmInstructionOperand.Unsigned(0)));
                End();
                End();
            });
            Schedule(loop.ContinueBody, scope.InsideLoop(3, loopBreak: 2, loopContinue: 0));
            Then(() => End());
            Schedule(loop.Body, scope.InsideLoop(4, loopBreak: 3, loopContinue: 0));
        }

        // The condition guards entry and repeats at the bottom, so each iteration falls through its body and takes
        // only the back edge.
        private void BeginRotatedLoop(StructuredLoop loop, StructuredBlockOccurrence condition, EmissionScope scope)
        {
            var context = scope.Context;
            Write(WasmOpcodes.Block);
            Write(WasmOpcodes.Block);
            emitter.EmitConditionValue(
                code,
                context,
                emitBlock(
                    condition,
                    true,
                    condition.Role == StructuredBlockRole.Owner, context));
            if (loop.ContinueWhenConditionTrue)
            {
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
            }
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.BranchIf,
                WasmInstructionOperand.Unsigned(0)));
            Write(WasmOpcodes.Loop);
            Write(WasmOpcodes.Block);
            Then(() => End());
            Schedule(loop.ExitBody, scope.Inside(1));
            Then(() =>
            {
                End();
                emitter.EmitConditionValue(code, context, emitBlock(condition, true, false, context));
                if (!loop.ContinueWhenConditionTrue)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
                }
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.BranchIf,
                    WasmInstructionOperand.Unsigned(0)));
                End();
                End();
            });
            // A continue in the continuation still reaches the condition.
            Schedule(loop.ContinueBody, scope.InsideLoop(4, loopBreak: 3, loopContinue: 0));
            Then(() =>
            {
                End();
                Write(WasmOpcodes.Block);
            });
            // With nothing to run between a continue and the bottom test, each continue that does not end the body runs
            // the test itself.
            Schedule(loop.Body, scope.InsideLoop(4, loopBreak: 3, loopContinue: 0) with
            {
                RotatedTest = loop.ContinueBody.Regions.IsEmpty
                    ? new RotatedLoopTest(condition, loop.ContinueWhenConditionTrue)
                    : null,
                EndsLoopBody = true,
            });
        }

        // A continue runs the rotated loop's test itself, except where the body's end reaches the test (RotatedLoopTest).
        private void EmitContinue(EmissionScope scope, int continueDepth)
        {
            if (scope.RotatedTest is { } test && !scope.EndsLoopBody)
            {
                EmitRotatedLoopContinue(test, continueDepth, scope.Context);
                return;
            }
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Branch, WasmInstructionOperand.Unsigned((uint)continueDepth)));
        }

        // A continue of a rotated loop (RotatedLoopTest): the loop's condition, then a branch back to the loop when it
        // holds and past the loop to its exit body when it fails. The loop is the block around the continue's block, and
        // the exit body follows the block around the loop.
        private void EmitRotatedLoopContinue(RotatedLoopTest test, int continueDepth, MethodEmissionContext context)
        {
            emitter.EmitConditionValue(code, context, emitBlock(test.Condition, true, false, context));
            if (!test.ContinueWhenConditionTrue)
            {
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
            }
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.BranchIf,
                WasmInstructionOperand.Unsigned((uint)(continueDepth + 1))));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned((uint)(continueDepth + 2))));
        }

        private void BeginPostTestLoop(StructuredPostTestLoop loop, EmissionScope scope)
        {
            var context = scope.Context;
            Write(WasmOpcodes.Block);
            Write(WasmOpcodes.Block);
            Write(WasmOpcodes.Loop);
            Write(WasmOpcodes.Block);
            Then(() => End());
            Schedule(loop.ExitBody, scope.Inside(1));
            Then(() =>
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Branch,
                    WasmInstructionOperand.Unsigned(1)));
                End();
                End();
                End();
            });
            Schedule(loop.ContinueBody, scope.InsideLoop(4, loopBreak: 3, loopContinue: 1));
            Then(() =>
            {
                End();
                emitter.EmitConditionValue(
                    code,
                    context,
                    emitBlock(
                        loop.Condition,
                        true,
                        loop.Condition.Role == StructuredBlockRole.Owner, context));
                if (!loop.ContinueWhenConditionTrue)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
                }
                Write(WasmOpcodes.If);
            });
            // Post-test structuring maps continue markers to the loop header, not to the condition following this
            // body block.
            Schedule(loop.Body, scope.InsideLoop(4, loopBreak: 3, loopContinue: 1));
        }

        // A block, loop or if without results.
        private void Write(byte opcode) => code.Write(WasmInstruction.WithOperand(
            opcode,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));

        private void End() => code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }


    // CallFree leaves a loop alone when its condition calls: the bottom copy
    // would be the callee's second call site.
    internal static bool Rotates(LoopRotationPolicy policy, StructuredMethod method, StructuredBlockId condition) =>
        policy switch
        {
            LoopRotationPolicy.Guarded => true,
            LoopRotationPolicy.CallFree => !method.Blocks[condition].Instructions.Any(instruction =>
                instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or
                    CilOperation.CallIndirect or CilOperation.NewObject),
            _ => false,
        };

    private void EmitConditionValue(
        IWasmInstructionWriter code,
        MethodEmissionContext context,
        ConditionValue condition)
        => conditions.Emit(code, context, condition);

    // A loop the lazy frame plan names enters the frame before it begins, so its passes run with it entered; the root
    // slots it keeps for all its passes are written next.
    private void EnterBeforeLoop(IWasmInstructionWriter code, StructuredRegion loop, MethodEmissionContext context)
    {
        if (context.LazyRootFrame?.EntryLoops.Contains(loop) == true)
        {
            _lazyRootFrames.Emit(code, LazyRootFrameStep.Ensure, context);
        }
        _loopRoots.Emit(code, loop, context);
    }
}
