// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdByteShuffles;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Narrow truncates each lane, so it keeps the low half of every lane of both vectors; Wasm's narrowing instructions
// saturate instead.
internal sealed class SimdVectorNarrowIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        if (lane.Shape == SimdLaneShape.F64)
        {
            Load(request, code, 0);
            Simd(code, F32x4DemoteF64x2Zero);
            Load(request, code, 1);
            Simd(code, F32x4DemoteF64x2Zero);
            Shuffle(code, LowWords);
        }
        else
        {
            Load(request, code, 0);
            Load(request, code, 1);
            Shuffle(code, lane.Shape switch
            {
                SimdLaneShape.I16 => EvenBytes,
                SimdLaneShape.I32 => EvenHalfwords,
                SimdLaneShape.I64 => EvenWords,
                _ => throw Unsupported(request.Intrinsic, lane),
            });
        }
        Set(code, request.Local(0, CliValueKind.V128));
    }
}
