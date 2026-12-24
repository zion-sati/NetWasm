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

// WidenLower and WidenUpper.
internal sealed class SimdVectorWidenIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        var upper = request.Intrinsic == RuntimeIntrinsic.SimdWidenUpper;
        Load(request, code, 0);
        if (lane.Shape == SimdLaneShape.F32)
        {
            if (upper)
            {
                Load(request, code, 0);
                Shuffle(code, UpperWords);
            }
            Simd(code, F64x2PromoteLowF32x4);
        }
        else
        {
            Simd(code, (lane.Shape, upper, lane.Unsigned) switch
            {
                (SimdLaneShape.I8, false, false) => I16x8ExtendLowI8x16Signed,
                (SimdLaneShape.I8, true, false) => I16x8ExtendHighI8x16Signed,
                (SimdLaneShape.I8, false, true) => I16x8ExtendLowI8x16Unsigned,
                (SimdLaneShape.I8, true, true) => I16x8ExtendHighI8x16Unsigned,
                (SimdLaneShape.I16, false, false) => I32x4ExtendLowI16x8Signed,
                (SimdLaneShape.I16, true, false) => I32x4ExtendHighI16x8Signed,
                (SimdLaneShape.I16, false, true) => I32x4ExtendLowI16x8Unsigned,
                (SimdLaneShape.I16, true, true) => I32x4ExtendHighI16x8Unsigned,
                (SimdLaneShape.I32, false, false) => I64x2ExtendLowI32x4Signed,
                (SimdLaneShape.I32, true, false) => I64x2ExtendHighI32x4Signed,
                (SimdLaneShape.I32, false, true) => I64x2ExtendLowI32x4Unsigned,
                (SimdLaneShape.I32, true, true) => I64x2ExtendHighI32x4Unsigned,
                _ => throw Unsupported(request.Intrinsic, lane),
            });
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
