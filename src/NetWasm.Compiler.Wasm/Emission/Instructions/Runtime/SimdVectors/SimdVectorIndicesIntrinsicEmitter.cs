// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Indices is a constant whose lanes hold their own numbers.
internal sealed class SimdVectorIndicesIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        VectorConstant(code, [.. Enumerable.Range(0, Lanes(lane)).SelectMany(index => Bytes(index, lane))]);
        Set(code, request.Local(0, CliValueKind.V128));
    }

    private static byte[] Bytes(int index, SimdLane lane) => lane.Shape switch
    {
        SimdLaneShape.F32 => BitConverter.GetBytes((float)index),
        SimdLaneShape.F64 => BitConverter.GetBytes((double)index),
        _ => BitConverter.GetBytes((long)index)[..LaneSize(lane)],
    };
}
