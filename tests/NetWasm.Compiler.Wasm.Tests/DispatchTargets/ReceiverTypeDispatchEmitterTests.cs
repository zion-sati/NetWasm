// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class ReceiverTypeDispatchEmitterTests
{
    private static readonly MethodInstanceModel Declaration =
        Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));

    // The type id is read once, then dispatched on by the cases' runs; case i runs its own target.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheReceiversTypeIdPicksTheCase(bool hasFallback)
    {
        var first = new DispatchTargetModel(Reference("First"), Declaration);
        var second = new DispatchTargetModel(Reference("Second"), Declaration);
        var fallback = new DispatchTargetModel(Reference("Other"), Declaration);
        var request = Request(Declaration, [CliValueKind.ManagedReference], 1);
        var (keyed, targets, exceptions, code) = (new Keyed(), new Targets(), new Exceptions(), new RecordingInstructionWriter());

        new ReceiverTypeDispatchEmitter(keyed, targets, exceptions).Emit(
            Call(request), [new(first, Numbers.Type(3), Numbers.Type(5)), new(second, Numbers.Type(8), Numbers.Type(8))], hasFallback ? fallback : null, code, CreateFunctionIndexResolver());

        var typeId = request.Instruction.Context.NumericTemporaryI4;
        Assert.Equal([$"get {ReceiverLocal}", $"op {WasmOpcodes.I32Load} align 2", $"set {typeId}", "i32 300", "i32 300", hasFallback ? "i32 300" : "i32 400"],
            Written(code));
        Assert.Equal((typeId, false), (keyed.Dispatch!.KeyLocal, keyed.Dispatch.Wide));
        Assert.Equal([new(Numbers.Type(3), Numbers.Type(5)), new(Numbers.Type(8))], keyed.Dispatch.Ranges);
        Assert.Equal(hasFallback ? [first, second, fallback] : [first, second], targets.Emitted.Select(static item => item.Target));
        Assert.Equal(!hasFallback, exceptions.Thrown == (ManagedExceptionKind.DispatchMiss, request.Instruction.Context.ManagedThrowFunction));
    }

    [Fact]
    public void WithoutCasesTheFallbackRunsAndTheTypeIsNotRead()
    {
        var (targets, code) = (new Targets(), new RecordingInstructionWriter());

        new ReceiverTypeDispatchEmitter(new Keyed(), targets, new Exceptions()).Emit(Call(Request(Declaration, [CliValueKind.ManagedReference], 1)),
            [], new(Reference("Base"), Declaration), code, CreateFunctionIndexResolver());

        Assert.Equal(["i32 300"], Written(code));
    }

    [Fact]
    public void NeedsACallAndCode()
    {
        var emitter = new ReceiverTypeDispatchEmitter(new Keyed(), new Targets(), new Exceptions());

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, [], null, new RecordingInstructionWriter(), CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            Call(Request(Declaration, [CliValueKind.ManagedReference], 1)), [], null, null!, CreateFunctionIndexResolver()));
    }

    // Runs every case in order, then the fallback.
    private sealed class Keyed : IKeyedDispatchEmitter
    {
        public KeyedDispatch? Dispatch { get; private set; }

        public void Emit(IWasmInstructionWriter code, KeyedDispatch dispatch)
        {
            Dispatch = dispatch;
            for (var index = 0; index < dispatch.Ranges.Length; index++) dispatch.EmitCase(index);
            dispatch.EmitFallback();
        }

        public void Emit(IWasmInstructionWriter code, NumberedDispatch dispatch) => throw new NotSupportedException();

        public void Emit(IWasmInstructionWriter code, NumberMembership membership) => throw new NotSupportedException();
    }

    private sealed class Exceptions : IImplicitExceptionEmitter
    {
        public (ManagedExceptionKind, OptionalFunctionIndex) Thrown { get; private set; }

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunction)
        {
            Thrown = (kind, throwFunction);
            Mark(code, 400);
        }
    }
}
