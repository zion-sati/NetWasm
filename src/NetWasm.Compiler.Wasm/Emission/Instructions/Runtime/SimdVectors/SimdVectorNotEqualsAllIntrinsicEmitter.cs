// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The inequality operator: whether the vectors differ in any lane, which is the negation of equality in every lane.
internal sealed class SimdVectorNotEqualsAllIntrinsicEmitter(
    ISimdVectorLaneGuard lanes) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        Compare(request, code, resolved.Lane, SimdComparison.Equal);
        Simd(code, AllTrue(resolved.Lane.Bits));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        Set(code, request.Local(0, CliValueKind.I4));
    }
}
