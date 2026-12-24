// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal sealed class PackedSimdLaneMasker : IPackedSimdLaneMasker
{
    public void Mask(PackedSimdLowering lowering, IWasmInstructionWriter code, int indexArgument)
    {
        var laneBytes = lowering.LaneBytes;
        var lanes = Enumerable.Range(0, 16)
            .Select(i => i % laneBytes == 0 ? (byte)(i / laneBytes) : (byte)0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.FromBytes([(byte)V128Constant, .. lanes])));
        PackedSimdCode.Get(code, PackedSimdCode.Argument(lowering.Request, indexArgument));
        if (laneBytes == 8)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ExtendI32Unsigned));
        }
        PackedSimdCode.Simd(code, PackedSimdCode.Splat(laneBytes, floating: false));
        PackedSimdCode.Simd(code, laneBytes switch
        {
            1 => I8x16Equal,
            2 => I16x8Equal,
            4 => I32x4Equal,
            _ => I64x2Equal,
        });
    }
}
