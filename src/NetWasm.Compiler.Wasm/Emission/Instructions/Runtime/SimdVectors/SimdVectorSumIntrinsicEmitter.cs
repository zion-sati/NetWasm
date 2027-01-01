// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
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
        var summed = WidenByPairs(request, code, lane);
        SumLanes(request, code, summed, 0, Lanes(summed));
        Normalize(code, lane);
        Set(code, request.Local(0, request.Method.Signature.ReturnType));
    }

    // Adds neighboring 8-bit and 16-bit lanes into the operand's 32-bit lanes, and returns the lanes left to sum. The
    // result keeps only an 8-bit or 16-bit sum's low bits, which are the same whether the lanes are signed or not.
    private static SimdLane WidenByPairs(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, SimdLane lane)
    {
        if (lane.Shape is not (SimdLaneShape.I8 or SimdLaneShape.I16))
        {
            return lane;
        }
        Load(request, code, 0);
        if (lane.Shape == SimdLaneShape.I8)
        {
            Simd(code, I16x8AddPairwiseI8x16Unsigned);
        }
        Simd(code, I32x4AddPairwiseI16x8Unsigned);
        Set(code, request.Local(0, CliValueKind.V128));
        return new(SimdLaneShape.I32, lane.Unsigned);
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
