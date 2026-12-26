// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// MultiplyAddEstimate: the product rounds before the addend is added, unless relaxed SIMD lets the engine fuse them.
internal sealed class SimdVectorMultiplyAddEstimateIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        if (request.Instruction.Target.RelaxedSimd && lane.Shape is SimdLaneShape.F32 or SimdLaneShape.F64)
        {
            Operand(request, code, 0, lane);
            Operand(request, code, 1, lane);
            Load(request, code, 2);
            Simd(code, lane.Shape == SimdLaneShape.F32 ? F32x4RelaxedMultiplyAdd : F64x2RelaxedMultiplyAdd);
            Set(code, request.Local(0, CliValueKind.V128));
            return;
        }
        // Fixed-width SIMD has no fused multiply-add, so the product rounds before
        // the addend is added, as upstream's estimate does on hardware
        // without FMA and as Mono computes it.
        Product(request, code, lane);
        Load(request, code, 2);
        Simd(code, Binary(RuntimeIntrinsic.SimdAdd, lane));
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
