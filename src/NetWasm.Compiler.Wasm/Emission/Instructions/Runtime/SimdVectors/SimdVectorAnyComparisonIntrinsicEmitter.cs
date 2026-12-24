// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// EqualsAny, LessThanAny and the rest: whether the comparison holds in any lane.
internal sealed class SimdVectorAnyComparisonIntrinsicEmitter(
    ISimdVectorLaneGuard lanes,
    ISimdComparisonSelector comparison) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!lanes.TryResolve(request, code, out var resolved))
        {
            return;
        }
        Compare(request, code, resolved.Lane, comparison.Select(request));
        Simd(code, V128AnyTrue);
        Set(code, request.Local(0, CliValueKind.I4));
    }
}
