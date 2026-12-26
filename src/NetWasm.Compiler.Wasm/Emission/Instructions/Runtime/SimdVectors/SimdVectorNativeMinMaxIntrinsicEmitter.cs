// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// MinNative and MaxNative, lane by lane. A NaN or a pair of zeros gives the right operand, as upstream's
// `left < right ? left : right` does: pmin(a, b) is `b < a ? b : a`, so it takes the operands swapped. Relaxed SIMD
// leaves those lanes to the engine. Integer lanes have neither, and are Min and Max.
internal sealed class SimdVectorNativeMinMaxIntrinsicEmitter(
    ISimdVectorLaneGuard lanes,
    IRuntimeIntrinsicEmitter integerMinMax) : IRuntimeIntrinsicEmitter
{
    private readonly ISimdVectorLaneGuard _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IRuntimeIntrinsicEmitter _integerMinMax = integerMinMax ??
        throw new ArgumentNullException(nameof(integerMinMax));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!_lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        var maximum = request.Intrinsic == RuntimeIntrinsic.SimdMaximumNative;
        if (lane.Shape is not (SimdLaneShape.F32 or SimdLaneShape.F64))
        {
            _integerMinMax.Emit(
                request with { Intrinsic = maximum ? RuntimeIntrinsic.SimdMaximum : RuntimeIntrinsic.SimdMinimum }, code);
            return;
        }
        if (request.Instruction.Target.RelaxedSimd)
        {
            Load(request, code, 0);
            Load(request, code, 1);
            Simd(code, (lane.Shape, maximum) switch
            {
                (SimdLaneShape.F32, false) => F32x4RelaxedMinimum,
                (SimdLaneShape.F32, true) => F32x4RelaxedMaximum,
                (_, false) => F64x2RelaxedMinimum,
                (_, true) => F64x2RelaxedMaximum,
            });
        }
        else
        {
            Load(request, code, 1);
            Load(request, code, 0);
            Simd(code, (lane.Shape, maximum) switch
            {
                (SimdLaneShape.F32, false) => F32x4PseudoMinimum,
                (SimdLaneShape.F32, true) => F32x4PseudoMaximum,
                (_, false) => F64x2PseudoMinimum,
                (_, true) => F64x2PseudoMaximum,
            });
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
