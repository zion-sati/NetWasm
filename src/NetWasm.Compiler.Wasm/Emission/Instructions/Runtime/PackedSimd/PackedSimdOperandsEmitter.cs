// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// The operands in parameter order, then the instruction; one with a default memory argument when it is a memory shape.
internal sealed class PackedSimdOperandsEmitter(bool memory) : IPackedSimdShapeEmitter
{
    private static readonly byte[] I64SignBits =
        [0, 0, 0, 0, 0, 0, 0, 0x80, 0, 0, 0, 0, 0, 0, 0, 0x80];

    public void Emit(PackedSimdLowering lowering, IWasmInstructionWriter code)
    {
        var request = lowering.Request;
        for (var argument = 0; argument < request.Method.Signature.ParameterTypes.Length; argument++)
        {
            PackedSimdCode.Get(code, PackedSimdCode.Argument(request, argument));
            // Only the unsigned comparisons of two vectors flip the sign.
            if (lowering.FlipsSign)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.SimdPrefixed,
                    WasmInstructionOperand.FromBytes([(byte)V128Constant, .. I64SignBits])));
                PackedSimdCode.Simd(code, V128Xor);
            }
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            memory
                ? WasmInstructionOperand.PrefixedTriple(lowering.Opcode, 0, 0)
                : WasmInstructionOperand.Prefixed(lowering.Opcode)));
    }
}
