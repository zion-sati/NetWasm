// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Min and Max, lane by lane.
internal sealed class SimdVectorMinMaxIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        Load(request, code, 0);
        Load(request, code, 1);
        if (lane.Shape == SimdLaneShape.I64)
        {
            // No 64-bit integer minimum or maximum: select by comparison.
            Compare(
                request,
                code,
                lane,
                request.Intrinsic == RuntimeIntrinsic.SimdMaximum
                    ? SimdComparison.GreaterThan
                    : SimdComparison.LessThan);
            Simd(code, V128BitSelect);
        }
        else
        {
            Simd(code, Binary(request.Intrinsic, lane));
        }

        Set(code, request.Local(0, CliValueKind.V128));
    }
}
