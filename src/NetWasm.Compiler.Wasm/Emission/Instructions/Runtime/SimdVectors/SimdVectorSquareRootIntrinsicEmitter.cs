// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Sqrt: floating lanes in one instruction; integer lanes one by one, as upstream's Scalar<T>.Sqrt.
internal sealed class SimdVectorSquareRootIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        if (lane.IsFloating)
        {
            Load(request, code, 0);
            Simd(code, lane.Shape == SimdLaneShape.F32 ? F32x4SquareRoot : F64x2SquareRoot);
        }
        else
        {
            PerLane(code, lane, index =>
            {
                LoadLane(request, code, 0, lane, index);
                IntegerSquareRoot(code, lane);
            });
        }

        Set(code, request.Local(0, CliValueKind.V128));
    }

    // The square root of the value as float for 8-bit and 16-bit lanes and as double otherwise, truncated back with
    // saturation, so a negative value's NaN becomes 0.
    private static void IntegerSquareRoot(IWasmInstructionWriter code, SimdLane lane)
    {
        var (convert, root, truncate) = (lane.Shape, lane.Unsigned) switch
        {
            (SimdLaneShape.I8 or SimdLaneShape.I16, false) =>
                (WasmOpcodes.F32ConvertI32Signed, WasmOpcodes.F32SquareRoot, WasmOpcodes.I32TruncateSaturateF32Signed),
            (SimdLaneShape.I8 or SimdLaneShape.I16, true) =>
                (WasmOpcodes.F32ConvertI32Unsigned, WasmOpcodes.F32SquareRoot, WasmOpcodes.I32TruncateSaturateF32Unsigned),
            (SimdLaneShape.I32, false) =>
                (WasmOpcodes.F64ConvertI32Signed, WasmOpcodes.F64SquareRoot, WasmOpcodes.I32TruncateSaturateF64Signed),
            (SimdLaneShape.I32, true) =>
                (WasmOpcodes.F64ConvertI32Unsigned, WasmOpcodes.F64SquareRoot, WasmOpcodes.I32TruncateSaturateF64Unsigned),
            (_, false) =>
                (WasmOpcodes.F64ConvertI64Signed, WasmOpcodes.F64SquareRoot, WasmOpcodes.I64TruncateSaturateF64Signed),
            _ => (WasmOpcodes.F64ConvertI64Unsigned, WasmOpcodes.F64SquareRoot, WasmOpcodes.I64TruncateSaturateF64Unsigned),
        };
        code.Write(WasmInstruction.NoOperand(convert));
        code.Write(WasmInstruction.NoOperand(root));
        Saturate(code, truncate);
    }
}
