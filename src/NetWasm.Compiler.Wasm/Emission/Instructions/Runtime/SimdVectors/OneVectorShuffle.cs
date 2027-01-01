// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// A shuffle of one vector by byte lanes the compiler knows, where a lane of 16 or more reads zero. One that both engines
// lower to one dedicated instruction (DedicatedLanePermutations, which also finds an immediate reading the same bytes)
// is i8x16.shuffle of the vector and zero, or of the vector twice when no lane reads zero, which takes two bytes where a
// zero constant takes 18. Any other is i8x16.swizzle of the vector by a constant of its lanes. On aarch64 Cranelift
// lowers a swizzle to a one-register tbl whose indices, a constant, stay in a register across a loop, but any other
// immediate shuffle to a two-register tbl that moves its operands into a register pair and loads its immediate at every
// use; on x64 the swizzle costs one saturating add (an ALU operation off the shuffle port) before the pshufb the
// immediate shuffle would also run.
internal static class OneVectorShuffle
{
    // Leaves the shuffled vector of the local on the stack.
    internal static void Write(IWasmInstructionWriter code, int local, byte[] lanes)
    {
        Get(code, local);
        var readsZero = lanes.Any(static lane => lane >= 16);
        if (DedicatedLanePermutations.Equivalent(lanes, readsZero) is not { } dedicated)
        {
            VectorConstant(code, lanes);
            Simd(code, I8x16Swizzle);
            return;
        }
        if (readsZero)
        {
            VectorConstant(code, new byte[16]);
        }
        else
        {
            Get(code, local);
        }
        Shuffle(code, dedicated);
    }
}
