// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// The Wasm instructions the PackedSimd shapes are made of.
internal static class PackedSimdCode
{
    public static int Argument(RuntimeIntrinsicEmissionRequest request, int argument) =>
        request.Local(argument, request.Instruction.Stack[request.ArgumentBase + argument]);

    public static void Get(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)local)));

    public static void Set(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)local)));

    public static void Simd(IWasmInstructionWriter code, uint opcode) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.Prefixed(opcode)));

    public static uint Splat(int laneBytes, bool floating) => (laneBytes, floating) switch
    {
        (1, _) => I8x16Splat,
        (2, _) => I16x8Splat,
        (4, true) => F32x4Splat,
        (4, false) => I32x4Splat,
        (_, true) => F64x2Splat,
        _ => I64x2Splat,
    };

    public static void ExtractFirst(IWasmInstructionWriter code, int laneBytes, bool floating, bool signed) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.PrefixedPair((laneBytes, floating, signed) switch
            {
                (1, _, true) => I8x16ExtractLaneSigned,
                (1, _, false) => I8x16ExtractLaneUnsigned,
                (2, _, true) => I16x8ExtractLaneSigned,
                (2, _, false) => I16x8ExtractLaneUnsigned,
                (4, true, _) => F32x4ExtractLane,
                (4, false, _) => I32x4ExtractLane,
                (_, true, _) => F64x2ExtractLane,
                _ => I64x2ExtractLane,
            }, 0)));

    // A lane moves as its bits, so it loads and stores as an unsigned integer of its width whatever its element type.
    public static void Load(IWasmInstructionWriter code, int laneBytes)
    {
        var (opcode, alignment) = laneBytes switch
        {
            1 => (WasmOpcodes.I32Load8Unsigned, 0u),
            2 => (WasmOpcodes.I32Load16Unsigned, 1u),
            4 => (WasmOpcodes.I32Load, 2u),
            _ => (WasmOpcodes.I64Load, 3u),
        };
        code.Write(WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Memory(alignment, 0)));
    }

    public static void Store(IWasmInstructionWriter code, int laneBytes)
    {
        var (opcode, alignment) = laneBytes switch
        {
            1 => (WasmOpcodes.I32Store8, 0u),
            2 => (WasmOpcodes.I32Store16, 1u),
            4 => (WasmOpcodes.I32Store, 2u),
            _ => (WasmOpcodes.I64Store, 3u),
        };
        code.Write(WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Memory(alignment, 0)));
    }
}
