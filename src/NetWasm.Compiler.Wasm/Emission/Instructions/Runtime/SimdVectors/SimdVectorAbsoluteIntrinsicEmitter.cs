// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Abs, lane by lane; an unsigned lane is its own absolute value.
internal sealed class SimdVectorAbsoluteIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        Load(request, code, 0);
        if (!lane.Unsigned)
        {
            // Integer lanes wrap at MinValue, as upstream's Scalar<T>.Abs does.
            Simd(code, lane.Shape switch
            {
                SimdLaneShape.I8 => I8x16Absolute,
                SimdLaneShape.I16 => I16x8Absolute,
                SimdLaneShape.I32 => I32x4Absolute,
                SimdLaneShape.I64 => I64x2Absolute,
                SimdLaneShape.F32 => F32x4Absolute,
                _ => F64x2Absolute,
            });
        }

        Set(code, request.Local(0, CliValueKind.V128));
    }
}
