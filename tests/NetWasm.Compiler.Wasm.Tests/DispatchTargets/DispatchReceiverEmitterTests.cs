// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class DispatchReceiverEmitterTests
{
    private static readonly MethodInstanceModel Declaration =
        Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));

    // The receiver comes from its stack slot, or from the local the constrained emitter loaded it into.
    [Theory]
    [InlineData(WasmTarget.Wasm32, null)]
    [InlineData(WasmTarget.Wasm64, null)]
    [InlineData(WasmTarget.Wasm32, 55)]
    public void AnUnprovenReceiverIsCheckedForNull(WasmTarget target, int? constrained)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var request = Request(Declaration, [CliValueKind.I4, CliValueKind.ManagedReference], 1, argumentBase: 1) with
        {
            ConstrainedType = Reference("Constrained"),
        };
        var code = new RecordingInstructionWriter();
        var constrainedReceivers = new Constrained(constrained);
        var throws = new Throws();

        var receiver = new DispatchReceiverEmitter(layouts, constrainedReceivers, CreateAddressInstructions(layouts), throws, new ReceiverNullProver()).Emit(request, code);

        Assert.Equal(constrained ?? Slot(request, 1, CliValueKind.ManagedReference, layouts.Target), receiver);
        Assert.Equal((1, request.ConstrainedType), constrainedReceivers.Asked);
        Assert.Equal(
            [$"get {receiver}", Op(target == WasmTarget.Wasm64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero), "i32 7"],
            Written(code));
        Assert.Equal((ManagedExceptionKind.NullReference, request.Instruction.Context.ManagedThrowFunction), throws.Thrown);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProvenReceiverIsNotCheckedUnlessTheProofIsStale(bool stale)
    {
        var layouts = new RecordingLayoutProvider();
        var request = Request(Declaration, [CliValueKind.ManagedReference], 1);
        RegisterInstructionWriter(request.Instruction, new RecordingInstructionWriter());
        request = request with { Instruction = WithNonNullProof(request.Instruction, stale) };
        var code = new RecordingInstructionWriter();

        new DispatchReceiverEmitter(layouts, new Constrained(null), CreateAddressInstructions(layouts), new Throws(), new ReceiverNullProver()).Emit(request, code);

        Assert.Equal(stale, Written(code).Length != 0);
    }

    [Fact]
    public void NeedsARequestAndCode()
    {
        var layouts = new RecordingLayoutProvider();
        var emitter = new DispatchReceiverEmitter(layouts, new Constrained(null), CreateAddressInstructions(layouts), new Throws(), new ReceiverNullProver());

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, new RecordingInstructionWriter()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(Request(Declaration, [CliValueKind.ManagedReference], 1), null!));
    }

    private sealed class Constrained(int? local) : IConstrainedReferenceReceiverEmitter
    {
        public (int, CliTypeIdentity?) Asked { get; private set; }

        public int? Emit(InstructionEmissionRequest instruction, IWasmInstructionWriter code, int argumentBase, CliTypeIdentity? constrainedType)
        {
            Asked = (argumentBase, constrainedType);
            return local;
        }
    }

    private sealed class Throws : IConditionalExceptionEmitter
    {
        public (ManagedExceptionKind, OptionalFunctionIndex) Thrown { get; private set; }

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunction)
        {
            Thrown = (kind, throwFunction);
            Mark(code, 7);
        }
    }
}
