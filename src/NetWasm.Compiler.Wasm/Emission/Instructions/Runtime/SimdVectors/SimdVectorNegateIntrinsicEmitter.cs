// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Negate, lane by lane.
internal sealed class SimdVectorNegateIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        Load(request, code, 0);
        Simd(code, lane.Shape switch
        {
            SimdLaneShape.I8 => I8x16Negate,
            SimdLaneShape.I16 => I16x8Negate,
            SimdLaneShape.I32 => I32x4Negate,
            SimdLaneShape.I64 => I64x2Negate,
            SimdLaneShape.F32 => F32x4Negate,
            _ => F64x2Negate,
        });
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
