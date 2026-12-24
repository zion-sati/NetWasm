// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdByteShuffles;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Convert: the conversions between float and int lanes have SIMD instructions; the 64-bit ones convert lane by lane.
// Floating values truncate toward zero and saturate, with NaN becoming 0, as ConvertToInt32 and the rest do.
// ConvertToInt32Native and ConvertToUInt32Native leave NaN and overflow to the hardware, so relaxed SIMD may take them.
internal sealed class SimdVectorConvertIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var (lane, result) = (resolved.Lane, resolved.Result);
        switch (lane.Shape, result.Shape)
        {
            case (SimdLaneShape.F32, SimdLaneShape.I32):
                Load(request, code, 0);
                var relaxed = request.Instruction.Target.RelaxedSimd &&
                    request.Method.Definition.Name is "ConvertToInt32Native" or "ConvertToUInt32Native";
                Simd(code, (relaxed, result.Unsigned) switch
                {
                    (false, false) => I32x4TruncateSaturateF32x4Signed,
                    (false, true) => I32x4TruncateSaturateF32x4Unsigned,
                    (true, false) => I32x4RelaxedTruncateF32x4Signed,
                    (true, true) => I32x4RelaxedTruncateF32x4Unsigned,
                });
                break;
            case (SimdLaneShape.I32, SimdLaneShape.F32):
                Load(request, code, 0);
                Simd(code, lane.Unsigned ? F32x4ConvertI32x4Unsigned : F32x4ConvertI32x4Signed);
                break;
            case (SimdLaneShape.I64, SimdLaneShape.F64):
                PerLane(code, result, index =>
                {
                    LoadLane(request, code, 0, lane, index);
                    code.Write(WasmInstruction.NoOperand(
                        lane.Unsigned ? WasmOpcodes.F64ConvertI64Unsigned : WasmOpcodes.F64ConvertI64Signed));
                });
                break;
            case (SimdLaneShape.F64, SimdLaneShape.I64):
                PerLane(code, result, index =>
                {
                    LoadLane(request, code, 0, lane, index);
                    Saturate(code, result.Unsigned
                        ? WasmOpcodes.I64TruncateSaturateF64Unsigned
                        : WasmOpcodes.I64TruncateSaturateF64Signed);
                });
                break;
            default:
                throw Unsupported(request.Intrinsic, lane);
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
