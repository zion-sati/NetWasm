// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Divide(Vector128<T>, Vector128<T>) and the operators: floating lanes divide in one instruction, integer lanes one by
// one after the checks.
internal sealed class SimdVectorDivideIntrinsicEmitter(
    ISimdVectorLaneGuard lanes,
    ISimdVectorDivisionChecks checks) : IRuntimeIntrinsicEmitter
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
            if (ByScalar(request))
            {
                Get(code, request.Local(1, request.Method.Signature.ParameterTypes[1]));
                Simd(code, Splat(lane));
            }
            else
            {
                Load(request, code, 1);
            }
            Simd(code, lane.Shape == SimdLaneShape.F32 ? F32x4Divide : F64x2Divide);
        }
        else
        {
            checks.Check(request, code, lane);
            // No integer vector division: lane by lane, after the checks.
            PerLane(code, lane, index =>
            {
                LoadLane(request, code, 0, lane, index);
                Divisor(request, code, lane, index);
                code.Write(WasmInstruction.NoOperand((lane.Shape == SimdLaneShape.I64, lane.Unsigned) switch
                {
                    (true, true) => WasmOpcodes.I64DivideUnsigned,
                    (true, false) => WasmOpcodes.I64DivideSigned,
                    (false, true) => WasmOpcodes.I32DivideUnsigned,
                    _ => WasmOpcodes.I32DivideSigned,
                }));
            });
        }

        Set(code, request.Local(0, CliValueKind.V128));
    }
}
