// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Sum: the lanes added together.
internal sealed class SimdVectorSumIntrinsicEmitter(
    ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        SumLanes(request, code, lane, 0, Lanes(lane));
        Normalize(code, lane);
        Set(code, request.Local(0, request.Method.Signature.ReturnType));
    }

    // Pushes the sum of lanes [first, first + count) as the sum of its halves,
    // the order of the hardware's horizontal adds, so floating lanes sum as on
    // desktop. Integer sums wrap and do not depend on the order.
    private static void SumLanes(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        SimdLane lane,
        int first,
        int count)
    {
        if (count == 1)
        {
            LoadLane(request, code, 0, lane, first);
            return;
        }

        SumLanes(request, code, lane, first, count / 2);
        SumLanes(request, code, lane, first + count / 2, count / 2);
        code.Write(WasmInstruction.NoOperand(lane.Shape switch
        {
            SimdLaneShape.I64 => WasmOpcodes.I64Add,
            SimdLaneShape.F32 => WasmOpcodes.F32Add,
            SimdLaneShape.F64 => WasmOpcodes.F64Add,
            _ => WasmOpcodes.I32Add,
        }));
    }

    // An 8-bit or 16-bit result keeps its element type's range.
    private static void Normalize(IWasmInstructionWriter code, SimdLane lane)
    {
        switch (lane.Shape, lane.Unsigned)
        {
            case (SimdLaneShape.I8, false):
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Extend8Signed));
                break;
            case (SimdLaneShape.I16, false):
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Extend16Signed));
                break;
            case (SimdLaneShape.I8 or SimdLaneShape.I16, true):
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(lane.Shape == SimdLaneShape.I8 ? 0xFF : 0xFFFF)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32And));
                break;
        }
    }
}
