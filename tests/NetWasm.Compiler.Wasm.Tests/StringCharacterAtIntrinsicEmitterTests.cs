// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class StringCharacterAtIntrinsicEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Multiply, WasmOpcodes.I32Add)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Multiply, WasmOpcodes.I64Add)]
    public void ChecksBoundsAndLoadsACharacterForEachMemoryWidth(
        WasmTarget target,
        byte multiplyOpcode,
        byte addOpcode)
    {
        var layout = WasmTargetLayout.For(target);
        var layouts = new RecordingLayoutProvider(layout);
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.StringCharacterAt,
            [CliValueKind.ManagedReference, CliValueKind.I4]) with
        {
            Target = layout,
        };
        var code = new RecordingInstructionWriter();
        var emitter = ThroughContract(new StringCharacterAtIntrinsicEmitter(
            layouts,
            layouts,
            new ImplicitExceptionEmitter(layouts),
            CreateAddressInstructions(layouts), new ReceiverNullProver()));

        emitter.Emit(request, code);

        var bytes = code.ToArray();
        Assert.Contains(WasmOpcodes.I32LessThanSigned, bytes);
        Assert.Contains(WasmOpcodes.I32GreaterThanOrEqualUnsigned, bytes);
        Assert.Contains(multiplyOpcode, bytes);
        Assert.Contains(addOpcode, bytes);
        Assert.Contains(WasmOpcodes.I32Load16Unsigned, bytes);
        Assert.True(ContainsManagedThrow(bytes));
    }

    // A string the analysis proved non-null is not tested for null; its bounds still are.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProvenStringSkipsOnlyItsNullTest(bool proven)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.StringCharacterAt,
            [CliValueKind.ManagedReference, CliValueKind.I4]) with
        {
            Target = WasmTargetLayout.Wasm32,
        };
        if (proven)
        {
            request = request with { Call = request.Call with { Instruction = WithNonNullProof(request.Instruction, stale: false) } };
        }
        var code = new RecordingInstructionWriter();

        ThroughContract(new StringCharacterAtIntrinsicEmitter(
            layouts,
            layouts,
            new ImplicitExceptionEmitter(layouts),
            CreateAddressInstructions(layouts), new ReceiverNullProver())).Emit(request, code);

        var opcodes = code.ToInstructions().Select(instruction => instruction.Opcode).ToArray();
        Assert.Equal(!proven, opcodes.Contains(WasmOpcodes.I32EqualZero));
        Assert.Contains(WasmOpcodes.I32GreaterThanOrEqualUnsigned, opcodes);
    }

    private static IRuntimeIntrinsicEmitter ThroughContract(
        StringCharacterAtIntrinsicEmitter emitter) => new[]
        {
            emitter,
        }.Cast<IRuntimeIntrinsicEmitter>().Single();
}
