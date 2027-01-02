// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdByteShuffles;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// AddSaturate and SubtractSaturate: a result outside the lane's range becomes the nearest value inside it. Wasm has the
// instructions for 8-bit and 16-bit lanes only, and floating-point lanes have nothing to saturate.
internal sealed class SimdVectorSaturatingArithmeticIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        var add = request.Intrinsic == RuntimeIntrinsic.SimdAddSaturate;
        switch (lane.Shape, lane.Unsigned)
        {
            case (SimdLaneShape.I8, false):
                Direct(request, code, add ? I8x16AddSaturateSigned : I8x16SubtractSaturateSigned);
                break;
            case (SimdLaneShape.I8, true):
                Direct(request, code, add ? I8x16AddSaturateUnsigned : I8x16SubtractSaturateUnsigned);
                break;
            case (SimdLaneShape.I16, false):
                Direct(request, code, add ? I16x8AddSaturateSigned : I16x8SubtractSaturateSigned);
                break;
            case (SimdLaneShape.I16, true):
                Direct(request, code, add ? I16x8AddSaturateUnsigned : I16x8SubtractSaturateUnsigned);
                break;
            case (SimdLaneShape.I32, true):
                UnsignedWords(request, code, add);
                break;
            case (SimdLaneShape.I64, true):
                UnsignedLongs(request, code, add);
                break;
            case (SimdLaneShape.I32 or SimdLaneShape.I64, false):
                Signed(request, code, lane, add);
                break;
            default:
                Direct(request, code, Wrapping(lane, add));
                break;
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }

    private static uint Wrapping(SimdLane lane, bool add) =>
        Binary(add ? RuntimeIntrinsic.SimdAdd : RuntimeIntrinsic.SimdSubtract, lane);

    private static void Direct(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, uint instruction)
    {
        Load(request, code, 0);
        Load(request, code, 1);
        Simd(code, instruction);
    }

    // min(left, ~right) + right cannot pass the maximum, nor max(left, right) - right fall below zero.
    private static void UnsignedWords(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, bool add)
    {
        Load(request, code, 0);
        Load(request, code, 1);
        if (add)
        {
            Simd(code, V128Not);
        }
        Simd(code, add ? I32x4MinimumUnsigned : I32x4MaximumUnsigned);
        Load(request, code, 1);
        Simd(code, add ? I32x4Add : I32x4Subtract);
    }

    // Wasm compares 64-bit lanes only as signed, so both sides have their sign bit flipped. A sum overflows when left is
    // above ~right, whose flipped sign bit leaves right with its other bits inverted, and gets every bit set. A
    // difference is below zero when right is above left, and gets every bit cleared.
    private static void UnsignedLongs(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, bool add)
    {
        Direct(request, code, add ? I64x2Add : I64x2Subtract);
        Load(request, code, add ? 0 : 1);
        VectorConstant(code, I64SignBits);
        Simd(code, V128Xor);
        Load(request, code, add ? 1 : 0);
        VectorConstant(code, add ? Repeat(8, long.MaxValue) : I64SignBits);
        Simd(code, V128Xor);
        Simd(code, I64x2GreaterThanSigned);
        Simd(code, add ? V128Or : V128AndNot);
    }

    // Without overflow, adding a negative lane gives less than left and subtracting one gives more. A lane that breaks
    // this has overflowed, and its wrapped sign is the opposite of the sign it should have.
    private static void Signed(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, SimdLane lane, bool add)
    {
        var left = request.Local(0, CliValueKind.V128);
        var right = request.Local(1, CliValueKind.V128);
        SignOf(code, right, lane);
        Direct(request, code, Wrapping(lane, add));
        var wrapped = right;
        Set(code, wrapped);
        Get(code, add ? left : wrapped);
        Get(code, add ? wrapped : left);
        Simd(code, lane.Shape == SimdLaneShape.I32 ? I32x4GreaterThanSigned : I64x2GreaterThanSigned);
        Simd(code, V128Xor);
        var overflowed = left;
        Set(code, overflowed);

        SignOf(code, wrapped, lane);
        VectorConstant(code, lane.Shape == SimdLaneShape.I32 ? Repeat(4, int.MinValue) : I64SignBits);
        Simd(code, V128Xor);
        Get(code, wrapped);
        Get(code, overflowed);
        Simd(code, V128BitSelect);
    }

    private static void SignOf(IWasmInstructionWriter code, int local, SimdLane lane)
    {
        Get(code, local);
        Constant(code, wide: false, LaneSize(lane) * 8 - 1);
        Simd(code, Shift(RuntimeIntrinsic.SimdShiftRightArithmetic, lane));
    }
}
