// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// A System.Runtime.Intrinsics.Wasm.RelaxedSimd call: its vectors in parameter order, then the instruction.
internal sealed class RelaxedSimdIntrinsicEmitter : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!RelaxedSimdInstructions.TryGet(request.Method.Definition, out var instruction))
        {
            throw new InvalidOperationException($"{request.Method.Definition.Name} has no RelaxedSimd lowering.");
        }
        var signature = request.Method.Signature;
        for (var argument = 0; argument < signature.ParameterTypes.Length; argument++)
        {
            PackedSimdCode.Get(code, PackedSimdCode.Argument(request, argument));
        }
        PackedSimdCode.Simd(code, instruction.Opcode);
        PackedSimdCode.Set(code, request.Local(0, signature.ReturnType));
    }
}
