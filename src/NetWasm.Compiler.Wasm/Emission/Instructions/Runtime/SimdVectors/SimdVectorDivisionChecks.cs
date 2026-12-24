// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdLaneOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// SimdLane by lane, as upstream's Scalar<T>.Divide: a zero divisor throws, and so does MinValue / -1 in 32-bit and 64-bit
// signed lanes, whose quotient overflows. Narrower lanes divide as int and keep the low bits. The checks all precede the
// division, which has no other effect, so the first lane that fails decides the exception as it does upstream.
internal sealed class SimdVectorDivisionChecks(IImplicitExceptionEmitter exceptions) : ISimdVectorDivisionChecks
{
    public void Check(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, SimdLane lane)
    {
        var wide = lane.Shape == SimdLaneShape.I64;
        var overflows = !lane.Unsigned && lane.Shape is SimdLaneShape.I32 or SimdLaneShape.I64;
        for (var index = 0; index < Lanes(lane); index++)
        {
            if (index == 0 || !ByScalar(request))
            {
                Divisor(request, code, lane, index);
                code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero));
                Throw(request, code, ManagedExceptionKind.DivideByZero);
            }
            if (overflows)
            {
                LoadLane(request, code, 0, lane, index);
                Constant(code, wide, wide ? long.MinValue : int.MinValue);
                code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
                Divisor(request, code, lane, index);
                Constant(code, wide, -1);
                code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32And));
                Throw(request, code, ManagedExceptionKind.Overflow);
            }
        }
    }

    private void Throw(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, ManagedExceptionKind kind)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, kind, request.Instruction.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
