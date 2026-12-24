// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Floor, Ceiling, Truncate and Round: floating lanes in one instruction. Integer lanes are whole already, and upstream
// returns them as they are.
internal sealed class SimdVectorRoundingIntrinsicEmitter(ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    private static readonly FrozenDictionary<RuntimeIntrinsic, (uint Single, uint Double)> Opcodes =
        new Dictionary<RuntimeIntrinsic, (uint, uint)>
        {
            [RuntimeIntrinsic.SimdFloor] = (F32x4Floor, F64x2Floor),
            [RuntimeIntrinsic.SimdCeiling] = (F32x4Ceiling, F64x2Ceiling),
            [RuntimeIntrinsic.SimdTruncate] = (F32x4Truncate, F64x2Truncate),
            // Midpoints round to even, as Math.Round does by default.
            [RuntimeIntrinsic.SimdRound] = (F32x4Nearest, F64x2Nearest),
        }.ToFrozenDictionary();

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        var lane = resolved.Lane;
        Load(request, code, 0);
        if (lane.IsFloating)
        {
            var opcodes = Opcodes[request.Intrinsic];
            Simd(code, lane.Shape == SimdLaneShape.F32 ? opcodes.Single : opcodes.Double);
        }

        Set(code, request.Local(0, CliValueKind.V128));
    }
}
