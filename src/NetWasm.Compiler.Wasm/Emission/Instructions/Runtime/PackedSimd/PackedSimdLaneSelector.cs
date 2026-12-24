// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// Byte lane i of the result reads byte index * laneBytes + i % laneBytes.
internal sealed class PackedSimdLaneSelector : IPackedSimdLaneSelector
{
    public void Select(PackedSimdLowering lowering, IWasmInstructionWriter code, int vectorArgument, int indexArgument)
    {
        var request = lowering.Request;
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, vectorArgument));
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, indexArgument));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(lowering.LaneBytes)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Multiply));
        PackedSimdCode.Simd(code, I8x16Splat);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.FromBytes([(byte)V128Constant, .. Enumerable.Range(0, 16).Select(i => (byte)(i % lowering.LaneBytes))])));
        PackedSimdCode.Simd(code, I8x16Add);
        PackedSimdCode.Simd(code, I8x16Swizzle);
    }
}
