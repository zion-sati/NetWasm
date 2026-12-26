// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// i8x16.shuffle takes its indices as an immediate, so indices only known when the program runs are checked, and then an index
// below 16 picks a lane of the first vector and 16 to 31 one of the second: a swizzle zeroes a lane whose index is 16 or more,
// and the second swizzle reads the indices less 16, wrapping the first vector's to 240 and above. Constant indices make a
// ShufflePairConstant instead (ConstantShuffleRewriter).
internal sealed class PackedSimdShuffleEmitter(IPackedSimdShuffleIndexChecker indices) : IPackedSimdShapeEmitter
{
    private readonly IPackedSimdShuffleIndexChecker _indices = indices ?? throw new ArgumentNullException(nameof(indices));

    public void Emit(PackedSimdLowering lowering, IWasmInstructionWriter code)
    {
        var request = lowering.Request;
        _indices.Check(lowering, code, 2);
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 0));
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 2));
        PackedSimdCode.Simd(code, I8x16Swizzle);
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 1));
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 2));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.FromBytes([(byte)V128Constant, .. Enumerable.Repeat((byte)16, 16)])));
        PackedSimdCode.Simd(code, I8x16Subtract);
        PackedSimdCode.Simd(code, I8x16Swizzle);
        PackedSimdCode.Simd(code, V128Or);
    }
}
