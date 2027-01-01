// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

// The code of each kind of handler. The marks stand for what others write: 1001 as the block begins, 1002 at its landing pad, 2000 for the
// protected code, 3000 for the handler and 4000 for where the method goes on.
public sealed class BarebonesThrownRegionTests
{
    private const int Stopped = 9, Thrown = 40, Release = 17;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ACatchTakesTheObjectOfTheProgramsOwnException(WasmTarget target)
    {
        var (instructions, contexts) = Emit(CilExceptionRegionKind.Catch, target, handlerThrows: true, releases: true);

        Assert.Equal(
        [
            Mark(1001), Block(), Block(Address(target)), Try(WasmInstructionOperand.TryTableCatch(WasmOpcodes.EmptyBlockType, 0, 0)),
            Block(), Mark(2000), End, End, Local(WasmOpcodes.Branch, 1), End,
            Local(WasmOpcodes.LocalSet, WasmLocalLayoutPlanner.GetEvaluationStackLocal(CreateContextOf(CilExceptionRegionKind.Catch).StackLocals, 0,
                CliValueKind.ManagedReference, WasmTargetLayout.For(target))),
            Mark(1002), Block(), Mark(3000), End, End, Mark(4000),
        ], instructions);
        Assert.Equal([true, false], contexts.Select(static context => !context.ProtectedBlocks.IsEmpty));
        Assert.DoesNotContain(contexts, static context => context.InFinallyHandler);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFaultHandlerPassesOnTheVeryExceptionItStopped(WasmTarget target)
    {
        var (instructions, _) = Emit(CilExceptionRegionKind.Fault, target, handlerThrows: false, releases: true);

        Assert.Equal(
        [
            Mark(1001), Block(), Block(Exception), TryForAny(0), Block(), Mark(2000), End, End, Local(WasmOpcodes.Branch, 1), End,
            Mark(1002), Block(), Mark(3000), End, ThrowRef, End, Mark(4000),
        ], instructions);
    }

    // A finally whose code throws nothing. So it is in a module whose throws the optimizer found never to run: no object is ever in flight.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AFinallyRunsForBothEnds(bool handlerThrows, bool releases)
    {
        var (instructions, contexts) = Emit(CilExceptionRegionKind.Finally, WasmTarget.Wasm32, handlerThrows, releases);

        Assert.Equal(
        [
            Constant(0), Local(WasmOpcodes.LocalSet, Stopped), Mark(1001), Block(Exception), Block(Exception), Block(Exception), TryForAny(0),
            Block(), Mark(2000), End, End, NoException, Local(WasmOpcodes.Branch, 1), End,
            Mark(1002), Constant(1), Local(WasmOpcodes.LocalSet, Stopped), End,
            Block(), Mark(3000), End,
            Local(WasmOpcodes.LocalGet, Stopped), WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero), Local(WasmOpcodes.BranchIf, 0),
            ThrowRef, End, WasmInstruction.NoOperand(WasmOpcodes.Drop), Mark(4000),
        ], instructions);
        Assert.Equal([false, true], contexts.Select(static context => context.InFinallyHandler));
    }

    // The object of the program's own exception is kept, since only it can be released when the handler's exception takes its place.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnExceptionThatLeavesAFinallyReplacesTheOneItStopped(WasmTarget target)
    {
        var (instructions, _) = Emit(CilExceptionRegionKind.Finally, target, handlerThrows: true, releases: true);

        var wide = target == WasmTarget.Wasm64;
        WasmInstruction[] isPresent = wide ? [WasmInstruction.NoOperand(WasmOpcodes.I64EqualZero), WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero)] : [];
        Assert.Equal(
        [
            Constant(0), Local(WasmOpcodes.LocalSet, Stopped), wide ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(0)) : Constant(0), Local(WasmOpcodes.LocalSet, Thrown), Mark(1001),
            Block(Exception), Block(Exception), Block(Exception), Block(Address(target)), TryForAny(1),
            Try(WasmInstructionOperand.TryTableCatch(WasmOpcodes.EmptyBlockType, 0, 1)),
            Block(), Mark(2000), End, End, End, NoException, Local(WasmOpcodes.Branch, 2), End,
            Local(WasmOpcodes.LocalSet, Thrown), NoException, End,
            Mark(1002), Constant(1), Local(WasmOpcodes.LocalSet, Stopped), End,
            Block(), Block(Exception), TryForAny(0), Block(), Mark(3000), End, End, Local(WasmOpcodes.Branch, 1), End,
            Local(WasmOpcodes.LocalGet, Thrown), Local(WasmOpcodes.Call, Release), ThrowRef, End,
            Local(WasmOpcodes.LocalGet, Stopped), WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero), Local(WasmOpcodes.BranchIf, 0),
            Local(WasmOpcodes.LocalGet, Thrown), .. isPresent,
            WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)),
            Local(WasmOpcodes.LocalGet, Thrown), Local(WasmOpcodes.Throw, 0), End,
            ThrowRef, End, WasmInstruction.NoOperand(WasmOpcodes.Drop), Mark(4000),
        ], instructions);
    }

    // The compiler merged a try's catches before.
    [Fact]
    public void OneTryHasOneHandler()
    {
        var clause = ExceptionRegionEmitterTests.Clause(CilExceptionRegionKind.Catch, null);
        var group = ExceptionRegionEmitterTests.Group(0, 1, [], [clause, clause], []);
        var program = new FakeProgram();
        var method = Structure(program, program.GetMethod(EntryKey), I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));

        Assert.Throws<InvalidOperationException>(() => Emitter(WasmTarget.Wasm32, true).Emit(new RecordingInstructionWriter(), method, group,
            ExceptionRegionEmitterTests.CreateContext(group), null!, new(group.Id, null), null, null, null, null));
    }

    [Fact]
    public void MissingPartsAreRefused()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var (payloads, restores, parts, continuations, handlers) =
            (new ExceptionPayloadBlockEmitter(layouts), new MarkedRestores(), new ProtectedPartsEmitter(), new MarkedContinuation(), new Handlers(true));
        Assert.Throws<ArgumentNullException>("layouts", () => new BarebonesThrownRegionEmitter(null!, payloads, restores, parts, continuations, handlers));
        Assert.Throws<ArgumentNullException>("payloads", () => new BarebonesThrownRegionEmitter(layouts, null!, restores, parts, continuations, handlers));
        Assert.Throws<ArgumentNullException>("restores", () => new BarebonesThrownRegionEmitter(layouts, payloads, null!, parts, continuations, handlers));
        Assert.Throws<ArgumentNullException>("protectedParts", () => new BarebonesThrownRegionEmitter(layouts, payloads, restores, null!, continuations, handlers));
        Assert.Throws<ArgumentNullException>("continuations", () => new BarebonesThrownRegionEmitter(layouts, payloads, restores, parts, null!, handlers));
        Assert.Throws<ArgumentNullException>("handlers", () => new BarebonesThrownRegionEmitter(layouts, payloads, restores, parts, continuations, null!));
    }

    private static readonly StructuredSequence Handler = new([]);

    private static MethodEmissionContext CreateContextOf(CilExceptionRegionKind kind) => ExceptionRegionEmitterTests.CreateContext(GroupOf(kind));

    private static StructuredExceptionGroup GroupOf(CilExceptionRegionKind kind) => ExceptionRegionEmitterTests.Group(0, 1,
        [new StructuredExceptionCode(StructuredSequence.Empty)], [ExceptionRegionEmitterTests.Clause(kind, null, Handler)], []);

    private static (List<WasmInstruction> Instructions, List<MethodEmissionContext> Contexts) Emit(
        CilExceptionRegionKind kind, WasmTarget target, bool handlerThrows, bool releases)
    {
        var program = new FakeProgram();
        var method = Structure(program, program.GetMethod(EntryKey), I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        var group = GroupOf(kind);
        var context = ExceptionRegionEmitterTests.CreateContext(group) with
        {
            ThrownExceptionRelease = releases ? OptionalFunctionIndex.At(Release) : default,
        };
        var code = new RecordingInstructionWriter();
        var contexts = new List<MethodEmissionContext>();
        foreach (var work in Emitter(target, handlerThrows).Emit(code, method, group, context, null!, new(group.Id, null), null, null, null, null))
        {
            code.Write(Mark(contexts.Count == 0 ? 2000 : 3000));
            contexts.Add(work.Context);
        }
        return ([.. code.ToInstructions()], contexts);
    }

    private static BarebonesThrownRegionEmitter Emitter(WasmTarget target, bool handlerThrows)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        return new(layouts, new ExceptionPayloadBlockEmitter(layouts), new MarkedRestores(), new ProtectedPartsEmitter(), new MarkedContinuation(),
            new Handlers(handlerThrows));
    }

    private static WasmInstruction Mark(int value) => Constant(value);

    private static WasmInstruction Constant(int value) => WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value));

    private static WasmInstruction Local(byte operation, int index) => WasmInstruction.WithOperand(operation, WasmInstructionOperand.Unsigned((uint)index));

    private static WasmInstruction Block(byte type = WasmOpcodes.EmptyBlockType) =>
        WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(type));

    private static WasmInstruction Try(WasmInstructionOperand handler) => WasmInstruction.WithOperand(WasmOpcodes.TryTable, handler);

    private static WasmInstruction TryForAny(uint label) => Try(WasmInstructionOperand.TryTableCatchAllRef(WasmOpcodes.EmptyBlockType, label));

    private static byte Address(WasmTarget target) => (byte)(target == WasmTarget.Wasm64 ? WasmValueType.I64 : WasmValueType.I32);

    private const byte Exception = (byte)WasmValueType.ExnRef;
    private static readonly WasmInstruction End = WasmInstruction.NoOperand(WasmOpcodes.End);
    private static readonly WasmInstruction ThrowRef = WasmInstruction.NoOperand(WasmOpcodes.ThrowRef);
    private static readonly WasmInstruction NoException = WasmInstruction.WithOperand(WasmOpcodes.ReferenceNull, WasmInstructionOperand.BlockType(Exception));

    private sealed class MarkedRestores : ILandingPadRestoreEmitter
    {
        public void Emit(IWasmInstructionWriter code, LandingPadRestoreStep step, MethodEmissionContext context, StructuredExceptionGroupId? group = null) =>
            code.Write(Mark(1000 + (int)step));
    }

    private sealed class MarkedContinuation : INormalContinuationEmitter
    {
        public IEnumerable<ExceptionRegionWork> Emit(IWasmInstructionWriter code, StructuredExceptionGroup group, MethodEmissionContext context,
            StructuredExceptionRegion region, int? loopBreakDepth, int? loopContinueDepth, int? dispatcherContinueDepth, int? enclosingLeaveDepth)
        {
            code.Write(Mark(4000));
            yield break;
        }
    }

    private sealed class Handlers(bool throws) : IHandlerThrowClassifier
    {
        public bool Classify(StructuredMethod method, StructuredExceptionClause clause) => throws;
    }
}
