// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Planning;

public sealed class ArrayLengthIntrinsicEmitterTests
{
    [Fact]
    public void EmitsLengthLoadAndNullFailurePath()
    {
        var layouts = new RecordingLayoutProvider();
        var emitter = new ArrayLengthIntrinsicEmitter(
            new ArrayLengthEmitter(
                layouts,
                new ArrayReceiverValidator(
                    new ImplicitExceptionEmitter(layouts),
                    CreateAddressInstructions(layouts), new ReceiverNullProver())));
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayNativeLength,
            [CliValueKind.ManagedReference]);

        emitter.Emit(request, GetCodeWriter(request.Instruction));

        var code = GetCodeBytes(request.Instruction);
        Assert.Contains(WasmOpcodes.If, code);
        Assert.Contains(WasmOpcodes.I32Load, code);
        Assert.Contains(WasmOpcodes.I32EqualZero, code);
    }

    // An array the analysis proved non-null as the call's object reads its length unchecked.
    [Fact]
    public void LengthCapabilitySkipsTheNullCheckOfAProvenArray()
    {
        var layouts = new RecordingLayoutProvider();
        var addresses = new RecordingAddressInstructionEmitter();
        var exceptions = new RecordingImplicitExceptionEmitter();
        var request = CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayNativeLength, [CliValueKind.ManagedReference]);
        request = request with { Call = request.Call with { Instruction = WithNonNullProof(request.Instruction, stale: false) } };

        new ArrayLengthEmitter(layouts, new ArrayReceiverValidator(exceptions, addresses, new ReceiverNullProver()))
            .EmitLength(request, GetCodeWriter(request.Instruction));

        Assert.Empty(addresses.Operations);
        Assert.Empty(exceptions.Kinds);
        Assert.Contains(WasmOpcodes.I32Load, GetCodeBytes(request.Instruction));
    }

    [Fact]
    public void LengthCapabilityRequestsNullCheckAndLoadsArrayHeader()
    {
        var layouts = new RecordingLayoutProvider();
        var addresses = new RecordingAddressInstructionEmitter();
        var exceptions = new RecordingImplicitExceptionEmitter();
        var emitter = new IArrayLengthEmitter[]
        {
            new ArrayLengthEmitter(
                layouts,
                new ArrayReceiverValidator(exceptions, addresses, new ReceiverNullProver())),
        }.Single();
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayNativeLength,
            [CliValueKind.ManagedReference]);

        emitter.EmitLength(request, GetCodeWriter(request.Instruction));

        Assert.Equal([AddressOperation.EqualZero], addresses.Operations);
        Assert.Equal([ManagedExceptionKind.NullReference], exceptions.Kinds);
        var code = GetCodeBytes(request.Instruction);
        Assert.Contains(WasmOpcodes.I32Load, code);
        Assert.Contains((byte)layouts.ArrayLengthOffset, code);
    }

    // The element count is stored unsigned and can pass int.MaxValue in a multidimensional array, so the native int the
    // intrinsic returns widens it without its sign on wasm64.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void NativeLengthWidensTheStoredCountUnsignedOnWasm64(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var addresses = new RecordingAddressInstructionEmitter();
        var exceptions = new RecordingImplicitExceptionEmitter();
        var request = CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayNativeLength,
            [CliValueKind.ManagedReference]) with
        { Target = WasmTargetLayout.For(target) };
        request = request with { Call = request.Call with { Instruction = WithNonNullProof(request.Instruction, stale: false) } };
        var writer = new RecordingInstructionWriter();

        new ArrayLengthEmitter(layouts, new ArrayReceiverValidator(exceptions, addresses, new ReceiverNullProver())).EmitLength(request, writer);

        var code = writer.ToInstructions();
        Assert.Equal(target == WasmTarget.Wasm64
            ? [WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.I64ExtendI32Unsigned, WasmOpcodes.LocalSet]
            : [WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.LocalSet], code.Select(item => item.Opcode));
        Assert.Equal((uint)layouts.ArrayLengthOffset, code[1].Operand!.Offset);
        Assert.Equal((uint)request.Local(0, CliValueKind.NativeInt), code[^1].Operand!.UnsignedValue);
    }

    [Fact]
    public void IntrinsicAdapterDelegatesToLengthCapability()
    {
        var capability = new RecordingArrayLengthEmitter();
        var emitter = new IRuntimeIntrinsicEmitter[]
        {
            new ArrayLengthIntrinsicEmitter(capability),
        }.Single();
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayNativeLength,
            [CliValueKind.ManagedReference]);

        emitter.Emit(request, GetCodeWriter(request.Instruction));

        Assert.Same(request, capability.Request);
        Assert.Same(GetCodeWriter(request.Instruction), capability.Writer);
    }

    private sealed class RecordingArrayLengthEmitter : IArrayLengthEmitter
    {
        public RuntimeIntrinsicEmissionRequest? Request { get; private set; }
        public IWasmInstructionWriter? Writer { get; private set; }

        public void EmitLength(
            RuntimeIntrinsicEmissionRequest request,
            IWasmInstructionWriter code)
        {
            Request = request;
            Writer = code;
        }
    }

    private sealed class RecordingAddressInstructionEmitter : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<AddressOperation> Operations { get; } = [];

        public void Emit(IWasmInstructionWriter code, int constant) =>
            throw new NotSupportedException();

        public void Emit(IWasmInstructionWriter code, AddressOperation operation) =>
            Operations.Add(operation);
    }

    private sealed class RecordingImplicitExceptionEmitter : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
