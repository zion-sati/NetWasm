// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.ObjectAllocation;

public sealed class RunAllocationEmitterTests
{
    // The bump leaves the outer block with the object in its temporary (O); what the bump cannot serve leaves the inner
    // one, publishes the roots and calls the fallback.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "i32", 4, 0)]
    [InlineData(WasmTarget.Wasm64, "i64", 8, 1)]
    public void TheRunIsBumpedOrRefilled(WasmTarget target, string address, int half, int references)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target)) { ObjectReferenceOffsets = references == 0 ? [] : [8] };
        var request = CreateInstructionRequest(CilOperation.NewObject, []);
        var (runtime, words) = (new Runtime(request), new RecordingInstructionWriter());

        Emitter(layouts, runtime).Emit(request, words, layouts.GetObjectLayout(TypeKey) with { Size = 24, TypeId = Numbers.Type(7) });

        string[] run = [$"{address} 24", "i32 7", $"i32 {references}", "AllocationRun"];
        string[] slot = [$"{address} 24", "AllocationSlot", $"{address}.add"];
        Assert.Equal(
        [
            "block", "block",
            "AllocationRunsEnabled", "i32.eqz", "br_if 0",
            .. run, $"load +{half}", .. run, "load +0", "tee O", .. slot, $"{address}.lt_u", "br_if 0",
            .. run, "get O", .. slot, "store +0",
            "get O", "i32 7", "store +0", "br 1",
            "end",
            "roots", $"{address} 24", "i32 7", "AllocateObjectFallback", "set O",
            "get O", $"{address}.eqz", "OutOfMemory",
            "end",
        ], Words(words, request.Context.ObjectTemporary));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var layouts = new RecordingLayoutProvider();
        var request = CreateInstructionRequest(CilOperation.NewObject, []);
        var emitter = Emitter(layouts, new Runtime(request));
        var layout = layouts.GetObjectLayout(TypeKey);
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, new RecordingInstructionWriter(), layout));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, null!, layout));
    }

    private const uint Marks = 10_000;
    private const uint RootsMark = 20_000;
    private const uint ThrowMark = 30_000;

    private static RunAllocationEmitter Emitter(RecordingLayoutProvider layouts, Runtime runtime) => new(
        layouts, new AddressInstructionEmitter(layouts), runtime,
        new RecordingRootPublicationEmitter(static (_, code, constructorCall) =>
        {
            Assert.False(constructorCall);
            Mark(code, RootsMark);
        }),
        new Throws());

    private static void Mark(IWasmInstructionWriter code, uint mark) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(mark)));

    private static string[] Words(RecordingInstructionWriter code, int temporary) => [.. code.ToInstructions().Select(item =>
    {
        string Local() => item.Operand.UnsignedValue == (uint)temporary ? "O" : "?";
        return item.Opcode == WasmOpcodes.LocalGet ? $"get {Local()}"
            : item.Opcode == WasmOpcodes.LocalSet ? $"set {Local()}"
            : item.Opcode == WasmOpcodes.LocalTee ? $"tee {Local()}"
            : item.Opcode == WasmOpcodes.I32Constant ? $"i32 {item.Operand.SignedValue}"
            : item.Opcode == WasmOpcodes.I64Constant ? $"i64 {item.Operand.Signed64Value}"
            : item.Opcode == WasmOpcodes.BranchIf ? $"br_if {item.Operand.UnsignedValue}"
            : item.Opcode == WasmOpcodes.Branch ? $"br {item.Operand.UnsignedValue}"
            : item.Opcode == WasmOpcodes.Block ? "block"
            : item.Opcode == WasmOpcodes.End ? "end"
            : item.Opcode == WasmOpcodes.I32EqualZero ? "i32.eqz"
            : item.Opcode == WasmOpcodes.I64EqualZero ? "i64.eqz"
            : item.Opcode == WasmOpcodes.I32Add ? "i32.add"
            : item.Opcode == WasmOpcodes.I64Add ? "i64.add"
            : item.Opcode == WasmOpcodes.I32LessThanUnsigned ? "i32.lt_u"
            : item.Opcode == WasmOpcodes.I64LessThanUnsigned ? "i64.lt_u"
            : item.Opcode == WasmOpcodes.I32Load || item.Opcode == WasmOpcodes.I64Load ? $"load +{item.Operand.Offset}"
            : item.Opcode == WasmOpcodes.I32Store || item.Opcode == WasmOpcodes.I64Store ? $"store +{item.Operand.Offset}"
            : item.Opcode != WasmOpcodes.Call ? $"op {item.Opcode}"
            : item.Operand.UnsignedValue == RootsMark ? "roots"
            : item.Operand.UnsignedValue >= ThrowMark ? $"{(ManagedExceptionKind)(item.Operand.UnsignedValue - ThrowMark)}"
            : $"{(RuntimeImportSymbol)(item.Operand.UnsignedValue - Marks)}";
    })];

    private sealed class Runtime(InstructionEmissionRequest request) : IRuntimeImportCallEmitter
    {
        public void Emit(IWasmInstructionWriter code, RuntimeImportSymbol symbol, RuntimeImportSelection selection)
        {
            Assert.Equal(request.Target.RuntimeImportSelection, selection);
            Mark(code, Marks + (uint)symbol);
        }
    }

    private sealed class Throws : IConditionalExceptionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunction) =>
            Mark(code, ThrowMark + (uint)kind);
    }
}
