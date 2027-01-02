// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdByteShuffles;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// NarrowWithSaturation between integer lanes: a lane outside the narrower type's range becomes the nearest value inside it.
internal sealed class SimdVectorNarrowSaturateIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        switch (lane.Shape, lane.Unsigned)
        {
            case (SimdLaneShape.I16, false):
                Signed(request, code, I8x16NarrowI16x8Signed);
                break;
            case (SimdLaneShape.I16, true):
                Unsigned(request, code, Repeat(2, byte.MaxValue), I16x8MinimumUnsigned, I8x16NarrowI16x8Unsigned);
                break;
            case (SimdLaneShape.I32, false):
                Signed(request, code, I16x8NarrowI32x4Signed);
                break;
            case (SimdLaneShape.I32, true):
                Unsigned(request, code, Repeat(4, ushort.MaxValue), I32x4MinimumUnsigned, I16x8NarrowI32x4Unsigned);
                break;
            case (SimdLaneShape.I64, false):
                SignedWords(request, code);
                break;
            case (SimdLaneShape.I64, true):
                UnsignedWords(request, code);
                break;
            default:
                throw Unsupported(request.Intrinsic, lane);
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }

    private static void Signed(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, uint narrow)
    {
        Load(request, code, 0);
        Load(request, code, 1);
        Simd(code, narrow);
    }

    // Wasm narrows to unsigned lanes from signed ones, so it would take the upper half of the unsigned range for
    // negative numbers. No lane is above the maximum when it narrows.
    private static void Unsigned(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        byte[] maximum,
        uint minimum,
        uint narrow)
    {
        foreach (var argument in (ReadOnlySpan<int>)[0, 1])
        {
            Load(request, code, argument);
            VectorConstant(code, maximum);
            Simd(code, minimum);
        }
        Simd(code, narrow);
    }

    // Wasm has no narrowing of 64-bit lanes. A value fits when its high word only repeats the sign of its low word;
    // any other becomes the largest or the smallest value, by the sign in the high word.
    private static void SignedWords(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var low = request.Local(0, CliValueKind.V128);
        var high = request.Local(1, CliValueKind.V128);
        Words(request, code, EvenWords);
        Words(request, code, OddWords);
        Set(code, high);
        Set(code, low);

        Get(code, low);
        SignOf(code, high);
        VectorConstant(code, Repeat(4, int.MaxValue));
        Simd(code, V128Xor);
        Get(code, high);
        SignOf(code, low);
        Simd(code, I32x4Equal);
        Simd(code, V128BitSelect);
    }

    // A value fits when its high word is zero; any other gets every bit set.
    private static void UnsignedWords(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        Words(request, code, EvenWords);
        Words(request, code, OddWords);
        VectorConstant(code, new byte[16]);
        Simd(code, I32x4NotEqual);
        Simd(code, V128Or);
    }

    private static void Words(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, byte[] words)
    {
        Load(request, code, 0);
        Load(request, code, 1);
        Shuffle(code, words);
    }

    private static void SignOf(IWasmInstructionWriter code, int local)
    {
        Get(code, local);
        Constant(code, wide: false, 31);
        Simd(code, I32x4ShiftRightSigned);
    }
}
